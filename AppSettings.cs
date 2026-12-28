using System.Text.Json;

namespace ZufeiBooster;

internal sealed class AppSettings
{
    public bool ScanOnOpening { get; set; } = true;
    public bool SkipFilesInUse { get; set; } = true;
    public bool SaveReport { get; set; } = false;
    public bool CompletionNotice { get; set; } = true;
    public DateTime? LastCleanup { get; set; }
    public bool KeepBoostOnClose { get; set; } = true;
    public bool AutoBoost { get; set; } = false;
    public bool MinimizeToTray { get; set; } = false;
    public bool ShowWelcome { get; set; } = true;
    public float UiScale { get; set; } = 1.0f;
    public List<string> ChangeLog { get; set; } = new();
    public bool FakeFps { get; set; } = false;
    public int FakeFpsFactor { get; set; } = 8;
    public bool FakeFpsOverlay { get; set; } = false;
    public int FakeFpsOffX { get; set; } = 14;
    public int FakeFpsOffY { get; set; } = 40;

    public bool AimAssist { get; set; } = false;
    public int AimStrength { get; set; } = 45;
    public int AimDeadzone { get; set; } = 3;
    public int AimMaxStep { get; set; } = 28;
    public int AimFov { get; set; } = 200;
    public int AimHz { get; set; } = 45;
    public double AimGain { get; set; } = 0.55;
    public double AimHeadMul { get; set; } = 0.75;
    public int AimKeyVk { get; set; } = 0x12;
    public string AimMode { get; set; } = "Assist";
    public bool AimRecoil { get; set; } = false;
    public int AimRecoilStrength { get; set; } = 70;
    public string AimWeapon { get; set; } = "AR";
    public bool AimCrosshair { get; set; } = false;
    public string AimCrossStyle { get; set; } = "Cross";
    public int AimCrossSize { get; set; } = 14;
    public int AimCrossGap { get; set; } = 5;
    public int AimCrossThick { get; set; } = 2;
    public string AimCrossColor { get; set; } = "Green";
    public int AimCrossOpacity { get; set; } = 80;
    public int AimCrossOffX { get; set; } = 0;
    public int AimCrossOffY { get; set; } = 0;
    public int AimDpi { get; set; } = 800;
    public int AimCm360 { get; set; } = 25;
    public int AimK { get; set; } = 2000000;
    public bool FakeFpsHook { get; set; } = true;

    public void AddLog(string message)
    {
        ChangeLog.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}");
        if (ChangeLog.Count > 300) ChangeLog.RemoveRange(0, ChangeLog.Count - 300);
    }
    public string ThemeName { get; set; } = "Cyan";
    public string? PowerPlanBackup { get; set; }
    public Dictionary<string, string?> RegBackup { get; set; } = new();

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZufeiBooster");

    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}
