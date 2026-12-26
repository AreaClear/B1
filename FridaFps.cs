using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ZufeiBooster;

internal static class FridaFps
{
    private const string Package = "com.dts.freefireth";
    private const string Device = "127.0.0.1:5555";
    private const string Remote = "/data/local/tmp/frida-server";

    private static Process? runner;
    private static string? adb;
    private static string? su;
    private static readonly StringBuilder log = new();

    /// <summary>Tools/fps.js - the build copies it next to the exe.</summary>
    private static string ScriptTemplate
    {
        get
        {
            try
            {
                string p = Path.Combine(AppContext.BaseDirectory, "Tools", "fps.js");
                return File.Exists(p) ? File.ReadAllText(p) : "";
            }
            catch { return ""; }
        }
    }

    public static bool Running => runner is not null && !runner.HasExited;

    private static void Append(string s)
    {
        lock (log) { log.AppendLine(s); if (log.Length > 4000) log.Remove(0, log.Length - 4000); }
    }

    private static async Task<(int code, string output)> Run(string exe, string args, int timeoutMs)
    {
        var psi = new ProcessStartInfo(exe, args)
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        using var p = Process.Start(psi);
        if (p is null) return (-1, "start failed");
        var so = p.StandardOutput.ReadToEndAsync();
        var se = p.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(timeoutMs);
        try { await p.WaitForExitAsync(cts.Token); } catch { try { p.Kill(true); } catch { } }
        return (p.HasExited ? p.ExitCode : -1, (await so) + (await se));
    }

    private static Task<(int code, string output)> RunS(string exe, string args, int timeoutMs)
        => Run(exe, "-s " + Device + " " + args, timeoutMs);

    public static string? FindAdb()
    {
        if (adb is not null) return adb;
        foreach (string exe in new[] { "HD-Player", "MSIEmulator", "Bluestacks" })
            foreach (var p in Process.GetProcessesByName(exe))
            {
                try
                {
                    string? dir = Path.GetDirectoryName(p.MainModule?.FileName);
                    if (dir is null) continue;
                    string candidate = Path.Combine(dir, "HD-Adb.exe");
                    if (File.Exists(candidate)) { adb = candidate; return adb; }
                }
                catch { }
                finally { p.Dispose(); }
            }
        string? onPath = WhichOnPath("adb.exe");
        if (onPath is not null) { adb = onPath; return adb; }
        return null;
    }

    private static string? WhichOnPath(string exe)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (path is null) return null;
        foreach (string dir in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
            try { string full = Path.Combine(dir.Trim('"'), exe); if (File.Exists(full)) return full; } catch { }
        return null;
    }

    private static async Task<string?> EnsureServerAsync()
    {
        string bundled = Path.Combine(AppContext.BaseDirectory, "Tools", "frida-server");
        if (File.Exists(bundled)) return bundled;

        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZufeiBooster");
        string cache = Path.Combine(dir, "frida-server");
        if (File.Exists(cache)) return cache;
        Directory.CreateDirectory(dir);

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ZufeiBooster");
            string json = await http.GetStringAsync("https://api.github.com/repos/frida/frida/releases/latest");
            string? url = null;
            using (var doc = JsonDocument.Parse(json))
                foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
                {
                    string name = a.GetProperty("name").GetString() ?? "";
                    if (name.StartsWith("frida-server-") && name.Contains("android-x86_64") && name.EndsWith(".xz"))
                    { url = a.GetProperty("browser_download_url").GetString(); break; }
                }
            if (url is null) return null;

            string xz = Path.Combine(dir, "fs.xz");
            await File.WriteAllBytesAsync(xz, await http.GetByteArrayAsync(url));

            var psi = new ProcessStartInfo("python",
                "-c \"import lzma,shutil,sys; shutil.copyfileobj(lzma.open(sys.argv[1],'rb'), open(sys.argv[2],'wb'))\" \"" + xz + "\" \"" + cache + "\"")
            { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi)) { if (p is not null) await p.WaitForExitAsync(); }

            try { File.Delete(xz); } catch { }
            return File.Exists(cache) ? cache : null;
        }
        catch { return null; }
    }

    private static async Task<string?> FindSuAsync(string adbPath)
    {
        foreach (string candidate in new[] { "/system/xbin/bstk/su", "su" })
        {
            var r = await RunS(adbPath, "shell \"" + candidate + " -c id\"", 6000);
            if (r.output.Contains("uid=0")) return candidate;
        }
        return null;
    }

    public static async Task<(bool ok, string msg)> StartAsync(double factor)
    {
        await StopAsync();

        if (WhichOnPath("frida.exe") is null) return (false, "frida missing");
        string? adbPath = FindAdb();
        if (adbPath is null) return (false, "adb not found");

        await Run(adbPath, "connect " + Device, 8000);
        su = await FindSuAsync(adbPath);
        if (su is null) return (false, "no root");

        string? server = await EnsureServerAsync();
        if (server is null) return (false, "server download failed");

        var ls = await RunS(adbPath, "shell \"ls " + Remote + "\"", 8000);
        if (!ls.output.Contains("frida-server"))
        {
            var push = await RunS(adbPath, "push \"" + server + "\" " + Remote, 120000);
            if (push.code != 0) return (false, "push failed");
            await RunS(adbPath, "shell chmod 755 " + Remote, 8000);
        }

        await RunS(adbPath, "shell \"" + su + " -c 'pkill -f frida-server'\"", 8000);
        await RunS(adbPath, "shell \"" + su + " -c 'nohup " + Remote + " >/dev/null 2>&1 &'\"", 8000);
        await RunS(adbPath, "forward tcp:27042 tcp:27042", 8000);
        await Task.Delay(1500);

        var ps = await RunS(adbPath, "shell \"ps -A | grep frida-server\"", 8000);
        if (!ps.output.Contains("frida-server")) return (false, "server not running");

        string template = ScriptTemplate;
        if (template.Length == 0) return (false, "Tools/fps.js missing");

        string script = Path.Combine(Path.GetTempPath(), "zufei-fps.js");
        await File.WriteAllTextAsync(script,
            template.Replace("__FACTOR__", factor.ToString("0.#", CultureInfo.InvariantCulture)));

        bool ok = await Launch(" -n " + Package, script);
        if (!ok) ok = await Launch(" -f " + Package, script);

        return ok ? (true, "hooked") : (false, "attach failed");
    }

    private static async Task<bool> Launch(string target, string script)
    {
        var psi = new ProcessStartInfo("frida",
            "-H 127.0.0.1:27042" + target + " -l \"" + script + "\" --no-pause")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };

        runner = Process.Start(psi);
        if (runner is null) return false;

        _ = Task.Run(async () => { try { Append(await runner!.StandardOutput.ReadToEndAsync()); } catch { } });
        _ = Task.Run(async () => { try { Append(await runner!.StandardError.ReadToEndAsync()); } catch { } });

        await Task.Delay(5000);
        return !runner.HasExited;
    }

    public static async Task StopAsync()
    {
        try { if (runner is { HasExited: false }) runner.Kill(true); } catch { }
        runner?.Dispose();
        runner = null;

        if (adb is null) return;
        try { await RunS(adb, "forward --remove tcp:27042", 4000); } catch { }
        try { await RunS(adb, "shell \"" + (su ?? "su") + " -c 'pkill -f frida-server'\"", 4000); } catch { }
    }
}
