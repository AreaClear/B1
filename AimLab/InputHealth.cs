using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ZufeiBooster.AimLab;

internal sealed class HealthCheck
{
    public string Title = "", Sub = "";
    public Func<bool> IsFixed = () => false;
    public Func<bool> Fix = () => false;
    public Func<bool> Revert = () => false;
}

internal static class InputHealth
{
    private const string Mouse = @"Control Panel\Mouse";

    public static List<HealthCheck> Build(AppSettings s) => new()
    {
        new HealthCheck
        {
            Title = "Mouse acceleration", Sub = "Enhance pointer precision off",
            IsFixed = () => Read(Mouse, "MouseSpeed") == "0",
            Fix = () =>
            {
                Write(s, Mouse, "MouseSpeed", "0");
                Write(s, Mouse, "MouseThreshold1", "0");
                Write(s, Mouse, "MouseThreshold2", "0");
                return true;
            },
            Revert = () =>
            {
                Write(s, Mouse, "MouseSpeed", "1");
                Write(s, Mouse, "MouseThreshold1", "6");
                Write(s, Mouse, "MouseThreshold2", "10");
                return true;
            }
        },
        new HealthCheck
        {
            Title = "Pointer trails", Sub = "Off",
            IsFixed = () => Read(Mouse, "MouseTrails") == "0",
            Fix = () => Write(s, Mouse, "MouseTrails", "0"),
            Revert = () => Write(s, Mouse, "MouseTrails", "-1")
        },
        new HealthCheck
        {
            Title = "Pointer speed", Sub = "1:1, no divisor (10/10)",
            IsFixed = () => Read(Mouse, "MouseSensitivity") == "10",
            Fix = () => Write(s, Mouse, "MouseSensitivity", "10"),
            Revert = () => Write(s, Mouse, "MouseSensitivity", "10")
        }
    };

    private static string Read(string path, string name)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(path);
            return k?.GetValue(name)?.ToString() ?? "";
        }
        catch { return ""; }
    }

    private static bool Write(AppSettings s, string path, string name, string value)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(path, true);
            if (k == null) return false;

            string id = $"{path}|{name}";
            if (!s.RegBackup.ContainsKey(id))
                s.RegBackup[id] = k.GetValue(name) is object o ? "S:" + o : null;

            k.SetValue(name, value, RegistryValueKind.String);
            s.AddLog($"AimLab: {name} -> {value}");
            s.Save();
            Broadcast();
            return true;
        }
        catch { return false; }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);

    private static void Broadcast()
    {
        try { SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, IntPtr.Zero, IntPtr.Zero, 2, 500, out _); } catch { }
    }
}