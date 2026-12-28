using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ZufeiBooster;

/// <summary>Turns root on inside the emulator and verifies it. BlueStacks and LDPlayer are patched automatically.</summary>
internal static class EmulatorRoot
{
    private static readonly string[] EmulatorProcs =
    {
        "HD-Player", "dnplayer", "MEmu", "Nox", "AndroidEmulator", "GameLoop"
    };

    public static async Task<(bool ok, string msg)> EnsureRootAsync(string adb, Action<string>? status)
    {
        if (await IsRootedAsync(adb)) return (true, "root already on");

        string kind = Detect();
        if (kind == "nox") return (true, "Nox is rooted by default");

        if (kind == "bluestacks")
        {
            status?.Invoke("Enabling root in BlueStacks...");
            if (!PatchBlueStacks(out string bsMsg)) return (false, bsMsg);
            return await RebootAndCheckAsync(adb, status, bsMsg);
        }

        if (kind == "ldplayer")
        {
            status?.Invoke("Enabling root in LDPlayer...");
            if (!PatchLdPlayer(out string ldMsg)) return (false, ldMsg);
            return await RebootAndCheckAsync(adb, status, ldMsg);
        }

        return (false, "root this emulator once by hand: LDPlayer or BlueStacks work automatically");
    }

    public static async Task<bool> IsRootedAsync(string adb)
    {
        foreach (string candidate in new[] { "su", "/system/xbin/bstk/su" })
        {
            var r = await Shell(adb, "\"" + candidate + " -c id\"");
            if (r.Contains("uid=0")) return true;
        }
        return false;
    }

    private static string Detect()
    {
        foreach (string name in EmulatorProcs)
        {
            var list = Process.GetProcessesByName(name);
            bool any = list.Length > 0;
            foreach (var p in list) p.Dispose();
            if (!any) continue;

            if (name == "HD-Player") return "bluestacks";
            if (name == "dnplayer") return "ldplayer";
            if (name == "MEmu") return "memu";
            if (name == "Nox") return "nox";
            if (name == "AndroidEmulator") return "gameloop";
        }

        if (File.Exists(Path.Combine(ProgramData, "BlueStacks_nxt", "bluestacks.conf"))) return "bluestacks";
        if (FindLdConfigs().Count > 0) return "ldplayer";
        return "";
    }

    private static string ProgramData =>
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

    private static bool PatchBlueStacks(out string msg)
    {
        msg = "";
        string? conf = null;

        foreach (string folder in new[] { "BlueStacks_nxt", "BlueStacks" })
        {
            string path = Path.Combine(ProgramData, folder, "bluestacks.conf");
            if (File.Exists(path)) { conf = path; break; }
        }

        if (conf is null) { msg = "bluestacks.conf not found"; return false; }

        try
        {
            string text = File.ReadAllText(conf);
            var re = new Regex("^(bst\\.instance\\.[^.]+)\\.enable_root_access=.*$", RegexOptions.Multiline);
            int hits = re.Matches(text).Count;

            if (hits == 0)
            {
                msg = "root key not in bluestacks.conf - enable it in BlueStacks Settings > Advanced";
                return false;
            }

            if (!File.Exists(conf + ".zufei.bak")) File.Copy(conf, conf + ".zufei.bak", true);
            File.WriteAllText(conf, re.Replace(text, "$1.enable_root_access=\"1\""));
            msg = "root turned on in BlueStacks";
            return true;
        }
        catch (Exception ex)
        {
            msg = "BlueStacks config: " + ex.Message;
            return false;
        }
    }

    private static bool PatchLdPlayer(out string msg)
    {
        msg = "";
        var configs = FindLdConfigs();
        if (configs.Count == 0) { msg = "LDPlayer config not found"; return false; }

        int changed = 0;
        foreach (string file in configs)
        {
            try
            {
                string text = File.ReadAllText(file);
                var re = new Regex("\"rootPermission\"\\s*:\\s*(false|true)");
                if (!re.IsMatch(text)) continue;

                if (!File.Exists(file + ".zufei.bak")) File.Copy(file, file + ".zufei.bak", true);
                File.WriteAllText(file, re.Replace(text, "\"rootPermission\":true"));
                changed++;
            }
            catch { }
        }

        if (changed == 0)
        {
            msg = "rootPermission key not found - enable Root in LDPlayer Settings";
            return false;
        }

        msg = "root turned on in LDPlayer";
        return true;
    }

    private static List<string> FindLdConfigs()
    {
        var found = new List<string>();

        foreach (string name in new[] { "dnplayer", "ldconsole" })
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    string? dir = Path.GetDirectoryName(p.MainModule?.FileName);
                    if (dir is not null) AddLdConfigs(dir, found);
                }
                catch { }
                finally { p.Dispose(); }
            }

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                foreach (string root in new[]
                {
                    Path.Combine(drive.RootDirectory.FullName, "LDPlayer"),
                    Path.Combine(drive.RootDirectory.FullName, "Program Files", "LDPlayer"),
                    Path.Combine(drive.RootDirectory.FullName, "Program Files (x86)", "LDPlayer")
                })
                    if (Directory.Exists(root)) AddLdConfigs(root, found);
            }
            catch { }
        }

        return found;
    }

    private static void AddLdConfigs(string installDir, List<string> into)
    {
        try
        {
            string vms = Path.Combine(installDir, "vms", "config");
            if (!Directory.Exists(vms)) return;

            foreach (string f in Directory.GetFiles(vms, "*.config"))
                if (!into.Contains(f)) into.Add(f);
        }
        catch { }
    }

    private static async Task<(bool ok, string msg)> RebootAndCheckAsync(string adb, Action<string>? status, string okMsg)
    {
        status?.Invoke("Restarting the emulator...");
        await Exec(adb, "reboot");
        await Task.Delay(6000);

        for (int i = 0; i < 18; i++)
        {
            status?.Invoke("Waiting for root... " + (i + 1));
            await Task.Delay(4000);
            if (await IsRootedAsync(adb)) return (true, okMsg + " and verified");
        }

        return (false, okMsg + ", but not verified - restart the emulator and try again");
    }

    private static async Task<string> Shell(string adb, string command)
    {
        return await Exec(adb, "-s 127.0.0.1:5555 shell " + command);
    }

    private static async Task<string> Exec(string exe, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var p = Process.Start(psi);
            if (p is null) return "";

            var so = p.StandardOutput.ReadToEndAsync();
            var se = p.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(15000);
            try { await p.WaitForExitAsync(cts.Token); } catch { try { p.Kill(true); } catch { } }
            return (await so) + (await se);
        }
        catch { return ""; }
    }
}
