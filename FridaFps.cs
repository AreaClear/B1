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
    private const string LogFile = "/data/local/tmp/frida.log";

    private static Process? runner;
    private static string? adb;
    private static string? su;
    private static string? fridaExe;
    private static string? pythonExe;
    private static readonly StringBuilder log = new();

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

    private static string CacheDir
    {
        get
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZufeiBooster");
            Directory.CreateDirectory(d);
            return d;
        }
    }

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

    // ---------------- discovery ----------------

    public static string? FindAdb()
    {
        if (adb is not null) return adb;

        var map = new (string proc, string[] files)[]
        {
            ("HD-Player", new[] { "HD-Adb.exe" }),
            ("MSIEmulator", new[] { "HD-Adb.exe" }),
            ("dnplayer", new[] { "ld-adb.exe", "adb.exe" }),
            ("MEmu", new[] { "adb.exe" }),
            ("Nox", new[] { "nox_adb.exe" }),
            ("NoxVMHandle", new[] { "nox_adb.exe" }),
            ("AndroidEmulator", new[] { "adb.exe" }),
            ("GameLoop", new[] { "adb.exe" })
        };

        foreach (var (proc, files) in map)
            foreach (var p in Process.GetProcessesByName(proc))
            {
                try
                {
                    string? dir = Path.GetDirectoryName(p.MainModule?.FileName);
                    if (dir is null) continue;

                    foreach (string f in files)
                    {
                        string full = Path.Combine(dir, f);
                        if (File.Exists(full)) { adb = full; return adb; }
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }

        foreach (string exe in new[] { "adb.exe", "ld-adb.exe", "nox_adb.exe" })
        {
            string? onPath = WhichOnPath(exe);
            if (onPath is not null) { adb = onPath; return adb; }
        }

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

    private static string? FindPython()
    {
        if (pythonExe is not null) return pythonExe;

        foreach (string exe in new[] { "python.exe", "py.exe", "python3.exe" })
        {
            string? found = WhichOnPath(exe);
            if (found is not null) { pythonExe = found; return found; }
        }

        return null;
    }

    private static string? FindFrida()
    {
        if (fridaExe is not null && File.Exists(fridaExe)) return fridaExe;

        string? onPath = WhichOnPath("frida.exe");
        if (onPath is not null) { fridaExe = onPath; return onPath; }

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        foreach (string root in new[]
        {
            Path.Combine(local, "Programs", "Python"),
            Path.Combine(roaming, "Python"),
            Path.Combine(local, "Microsoft", "WindowsApps")
        })
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                foreach (string hit in Directory.GetFiles(root, "frida.exe", SearchOption.AllDirectories))
                {
                    fridaExe = hit;
                    return hit;
                }
            }
            catch { }
        }

        return null;
    }

    // ---------------- setup ----------------

    public static async Task<(bool ok, string msg)> SetupAsync(Action<string>? status)
    {
        string? python = FindPython();
        if (python is null) return (false, "Python is not installed. Install it from python.org, tick Add to PATH, then press Setup again.");

        if (FindFrida() is null)
        {
            status?.Invoke("Installing frida-tools...");
            await Run(python, "-m pip install --user --upgrade frida-tools", 300000);
            if (FindFrida() is null)
                return (false, "frida-tools install failed. Run by hand: " + python + " -m pip install --user frida-tools");
        }

        status?.Invoke("Looking for adb...");
        string? adbPath = FindAdb();
        if (adbPath is null) return (false, "adb not found. Start your emulator first.");

        await Run(adbPath, "connect " + Device, 8000);

        var (rooted, rootMsg) = await EmulatorRoot.EnsureRootAsync(adbPath, status);
        if (!rooted) return (false, rootMsg);

        status?.Invoke("Checking frida-server...");
        string arch = (await RunS(adbPath, "shell uname -m", 6000)).output.Trim();
        string? server = await EnsureServerAsync(arch, status);
        if (server is null) return (false, "frida-server download failed");

        return (true, "Ready. Turn the toggle on.");
    }

    private static async Task<string?> ServerVersionAsync()
    {
        string? frida = FindFrida();
        if (frida is null) return null;

        var r = await Run(frida, "--version", 20000);
        string v = r.output.Trim().Split('\n')[0].Trim();
        return v.Length > 0 && char.IsDigit(v[0]) ? v : null;
    }

    private static async Task<string?> EnsureServerAsync(string arch, Action<string>? status)
    {
        string? version = await ServerVersionAsync();
        if (version is null) return null;

        string abi = arch.Contains("aarch64") || arch.Contains("arm64") ? "android-arm64" : "android-x86_64";

        string bundled = Path.Combine(AppContext.BaseDirectory, "Tools", "frida-server-" + version);
        if (File.Exists(bundled)) return bundled;

        string cache = Path.Combine(CacheDir, "frida-server-" + version + "-" + abi);
        if (File.Exists(cache)) return cache;

        try
        {
            string url = "https://github.com/frida/frida/releases/download/" + version +
                         "/frida-server-" + version + "-" + abi + ".xz";

            status?.Invoke("Downloading frida-server " + version + "...");

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ZufeiBooster");

            string xz = Path.Combine(CacheDir, "fs.xz");
            await File.WriteAllBytesAsync(xz, await http.GetByteArrayAsync(url));

            string? python = FindPython();
            if (python is null) return null;

            status?.Invoke("Extracting...");
            var psi = new ProcessStartInfo(python,
                "-c \"import lzma,shutil,sys; shutil.copyfileobj(lzma.open(sys.argv[1],'rb'), open(sys.argv[2],'wb'))\" \"" + xz + "\" \"" + cache + "\"")
            { UseShellExecute = false, CreateNoWindow = true };

            using (var p = Process.Start(psi)) { if (p is not null) await p.WaitForExitAsync(); }

            try { File.Delete(xz); } catch { }
            return File.Exists(cache) ? cache : null;
        }
        catch { return null; }
    }

    // ---------------- run ----------------

    public static async Task<(bool ok, string msg)> StartAsync(double factor, Action<string>? status = null)
    {
        await StopAsync();

        string? frida = FindFrida();
        if (frida is null) return (false, "frida-tools not installed - press Setup");

        string? adbPath = FindAdb();
        if (adbPath is null) return (false, "adb not found - start your emulator");

        await Run(adbPath, "connect " + Device, 8000);

        su = null;
        if (await EmulatorRoot.IsRootedAsync(adbPath)) su = "su";

        if (su is null)
        {
            var (rooted, rootMsg) = await EmulatorRoot.EnsureRootAsync(adbPath, status);
            if (!rooted) return (false, rootMsg);
            su = "su";
        }

        string arch = (await RunS(adbPath, "shell uname -m", 6000)).output.Trim();
        if (arch.Length > 0 && !arch.Contains("x86") && !arch.Contains("arm"))
            return (false, "unknown emulator CPU: " + arch);

        string? version = await ServerVersionAsync();
        if (version is null) return (false, "frida-tools broken - reinstall");

        string? server = await EnsureServerAsync(arch, status);
        if (server is null) return (false, "frida-server download failed");

        string devVer = (await RunS(adbPath, "shell cat " + Remote + ".ver", 5000)).output.Trim();
        var ls = await RunS(adbPath, "shell \"ls " + Remote + "\"", 8000);
        bool needPush = devVer != version || !ls.output.Contains("frida-server");

        if (needPush)
        {
            status?.Invoke("Pushing frida-server...");
            await RunS(adbPath, "shell \"" + su + " -c 'pkill -f frida-server'\"", 8000);
            await Task.Delay(400);

            var push = await RunS(adbPath, "push \"" + server + "\" " + Remote, 180000);
            if (push.code != 0) return (false, "push failed - is the emulator rooted?");

            await RunS(adbPath, "shell \"" + su + " -c 'chmod 755 " + Remote + "'\"", 8000);
            await RunS(adbPath, "shell \"echo " + version + " > " + Remote + ".ver\"", 5000);
        }

        status?.Invoke("Starting frida-server...");
        await RunS(adbPath, "shell \"" + su + " -c 'pkill -f frida-server'\"", 8000);
        await Task.Delay(500);

        string start = "setsid " + Remote + " >" + LogFile + " 2>&1 < /dev/null &";
        await RunS(adbPath, "shell \"" + su + " -c '" + start + "'\"", 10000);

        bool up = false;
        for (int i = 0; i < 10 && !up; i++)
        {
            await Task.Delay(700);
            var pid = await RunS(adbPath, "shell pidof frida-server", 4000);
            if (pid.output.Trim().Length > 0) up = true;
        }

        if (!up)
        {
            string tail = (await RunS(adbPath, "shell cat " + LogFile, 6000)).output.Trim();
            if (tail.Length > 140) tail = tail.Substring(tail.Length - 140);
            return (false, tail.Length > 0 ? "server died: " + tail : "server not running");
        }

        await RunS(adbPath, "forward tcp:27042 tcp:27042", 8000);

        string template = ScriptTemplate;
        if (template.Length == 0) return (false, "Tools/fps.js missing");

        string script = Path.Combine(Path.GetTempPath(), "zufei-fps.js");
        await File.WriteAllTextAsync(script,
            template.Replace("__FACTOR__", factor.ToString("0.#", CultureInfo.InvariantCulture)));

        status?.Invoke("Attaching to the game...");
        bool ok = await Launch(frida, " -n " + Package, script);
        if (!ok) ok = await Launch(frida, " -f " + Package, script);

        return ok ? (true, "hooked") : (false, "attach failed");
    }

    private static async Task<bool> Launch(string frida, string target, string script)
    {
        var psi = new ProcessStartInfo(frida,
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
