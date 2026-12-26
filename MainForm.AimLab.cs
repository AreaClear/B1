using System.Diagnostics;
using ZufeiBooster.AimLab;
using ZufeiBooster.Overlay;

namespace ZufeiBooster;

public sealed partial class MainForm
{
    private AimEngine? aim;
    private AimPreview? aimPreview;
    private CrosshairForm? aimCross;
    private Label? aimStatus, aimDrillStats;
    private Toggle? aimMaster;
    private readonly List<HealthCheck> aimHealth = new();
    private Panel[] aimTabs = Array.Empty<Panel>();
    private readonly List<PillButton> aimTabButtons = new();
    private readonly List<PillButton> aimWeaponChips = new();
    private readonly List<string> aimRuns = new();
    private readonly System.Windows.Forms.Timer aimUi = new() { Interval = 400 };
    private bool aimUiWired;

    private AimEngine Aim => aim ??= new AimEngine(settings);

    private void BuildAimLab()
    {
        var p = NewPage(PgAim, "AimLab", "Head tracking, recoil and crosshair");

        string[] names = { "TUNE", "ASSIST", "RECOIL", "TEST" };
        aimTabs = new Panel[names.Length];
        aimTabButtons.Clear();

        for (int i = 0; i < names.Length; i++)
        {
            int idx = i;
            var b = new PillButton
            {
                Text = names[i],
                Location = new Point(30 + i * 104, 64),
                Size = new Size(98, 28),
                Font = Theme.F(8.5f, FontStyle.Bold)
            };
            b.Click += (_, _) => ShowAimTab(idx);
            aimTabButtons.Add(b);
            p.Controls.Add(b);
        }

        for (int i = 0; i < names.Length; i++)
        {
            var tab = new Page
            {
                Location = new Point(0, 96),
                Size = new Size(780, 334),
                Visible = false
            };
            p.Controls.Add(tab);
            aimTabs[i] = tab;
        }

        BuildAimTune(aimTabs[0]);
        BuildAimAssist(aimTabs[1]);
        BuildAimRecoil(aimTabs[2]);
        BuildAimTest(aimTabs[3]);

        ShowAimTab(0);

        if (!aimUiWired)
        {
            aimUiWired = true;
            aimUi.Tick += (_, _) => PumpAim();
        }
        aimUi.Start();

        if (settings.AimAssist || settings.AimRecoil || settings.AimCrosshair) Aim.Start();
    }

    private void ShowAimTab(int index)
    {
        for (int i = 0; i < aimTabs.Length; i++)
        {
            aimTabs[i].Visible = i == index;
            if (i >= aimTabButtons.Count) continue;
            aimTabButtons[i].Selected = i == index;
            aimTabButtons[i].Invalidate();
        }
    }

    private void BuildAimTune(Control t)
    {
        aimHealth.Clear();
        aimHealth.AddRange(InputHealth.Build(settings));

        var card = C(t, 30, 8, 380, 244);
        L(card, "Input pipeline", 16, 10, 300, 20, 9.5f, Theme.Text, true);
        L(card, "Shake 0 needs all three green.", 16, 28, 340, 16, 7.5f, Theme.Muted);

        for (int i = 0; i < aimHealth.Count; i++)
        {
            var hc = aimHealth[i];
            int y = 52 + i * 44;

            var dot = new Panel
            {
                Location = new Point(16, y + 4),
                Size = new Size(11, 11),
                BackColor = Theme.Muted
            };
            card.Controls.Add(dot);

            L(card, hc.Title, 40, y, 200, 18, 9, Theme.Text, true);
            L(card, hc.Sub, 40, y + 18, 200, 16, 7.5f, Theme.Muted);

            var state = dot;
            void Paint()
            {
                bool ok = hc.IsFixed();
                state.BackColor = ok ? Theme.Good : Theme.Danger;
            }
            Paint();

            B(card, "Fix", 250, y + 4, 50, 26, () => { hc.Fix(); Paint(); }, primary: true);
            B(card, "Undo", 306, y + 4, 58, 26, () => { hc.Revert(); Paint(); });
        }

        var sens = C(t, 420, 8, 330, 244);
        L(sens, "Sensitivity builder", 16, 10, 300, 20, 9.5f, Theme.Text, true);
        L(sens, "Starting point only.", 16, 28, 300, 16, 7.5f, Theme.Muted);

        Stepper(sens, 16, 48, "Mouse DPI", () => settings.AimDpi, v => settings.AimDpi = v, 200, 3200, 100);
        Stepper(sens, 16, 78, "cm per 360", () => settings.AimCm360, v => settings.AimCm360 = v, 10, 60, 5);
        Stepper(sens, 16, 108, "Calibration K", () => settings.AimK, v => settings.AimK = v, 200000, 8000000, 100000);

        var outLbl = L(sens, "", 16, 140, 300, 60, 8.5f, Theme.AccentHi, true);

        void Compute()
        {
            int s = (int)Math.Clamp(Math.Round(settings.AimK / (settings.AimDpi * (double)settings.AimCm360)), 20, 200);
            string a = "General " + s + "   Red Dot " + R(s, 0.90) + "   2x " + R(s, 0.80);
            string b = "4x " + R(s, 0.65) + "   AWM " + R(s, 0.50) + "   Free Look " + R(s, 1.25);
            outLbl.Text = a + "\n" + b;
        }
        Compute();

        B(sens, "Compute", 16, 202, 140, 30, Compute, primary: true);
        B(sens, "Copy", 164, 202, 140, 30, () =>
        {
            Clipboard.SetText(outLbl.Text.Replace("\n", "  "));
            MessageBox.Show("Copied. Paste these into the game settings.", AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        });
    }

    private static int R(int s, double mul)
    {
        return (int)Math.Clamp(Math.Round(s * mul), 0, 200);
    }

    private void BuildAimAssist(Control t)
    {
        aimPreview = new AimPreview(Aim);
        aimPreview.Location = new Point(30, 8);
        aimPreview.Size = new Size(200, 200);
        t.Controls.Add(aimPreview);

        aimStatus = L(t, "waiting for emulator", 30, 214, 200, 40, 7.5f, Theme.Muted);

        aimMaster = new Toggle
        {
            Location = new Point(250, 8),
            Size = new Size(44, 22),
            Checked = settings.AimAssist
        };
        aimMaster.CheckedChanged += (_, _) =>
        {
            settings.AimAssist = aimMaster!.Checked;
            settings.Save();
            if (settings.AimAssist) Aim.Start();
            RefreshAimCross();
        };
        t.Controls.Add(aimMaster);

        L(t, "Aim assist", 300, 10, 140, 18, 9, Theme.Text, true);
        L(t, "Pull the crosshair onto the head", 300, 26, 200, 16, 7.5f, Theme.Muted);

        Stepper(t, 250, 48, "Strength", () => settings.AimStrength, v => settings.AimStrength = v, 5, 100, 5);
        Stepper(t, 480, 48, "Deadzone px", () => settings.AimDeadzone, v => settings.AimDeadzone = v, 0, 20, 1);
        Stepper(t, 250, 78, "Max step px", () => settings.AimMaxStep, v => settings.AimMaxStep = v, 4, 120, 4);
        Stepper(t, 480, 78, "FOV radius", () => settings.AimFov, v => settings.AimFov = v, 140, 520, 20);
        Stepper(t, 250, 108, "Rate Hz", () => settings.AimHz, v => settings.AimHz = v, 20, 90, 5);
        Stepper(t, 480, 108, "Head offset x100",
            () => (int)Math.Round(settings.AimHeadMul * 100),
            v => settings.AimHeadMul = v / 100.0, 20, 140, 5);
        Stepper(t, 250, 138, "Gain x100",
            () => (int)Math.Round(settings.AimGain * 100),
            v => settings.AimGain = v / 100.0, 5, 300, 5);

        L(t, "Mode", 250, 172, 100, 18, 9, Theme.Text, true);

        string[] modes = { "Assist", "Lock" };
        for (int i = 0; i < modes.Length; i++)
        {
            string m = modes[i];
            var b = new PillButton
            {
                Text = m,
                Location = new Point(250 + i * 90, 192),
                Size = new Size(84, 26),
                Selected = settings.AimMode == m
            };
            b.Click += (_, _) => SetAimMode(t, m);
            t.Controls.Add(b);
        }

        B(t, "Calibrate gain", 250, 228, 140, 30, ShowGainHelp);
    }

    private void SetAimMode(Control t, string mode)
    {
        settings.AimMode = mode;
        settings.Save();

        foreach (Control c in t.Controls)
        {
            if (c is not PillButton pb) continue;
            if (pb.Text != "Assist" && pb.Text != "Lock") continue;
            pb.Selected = pb.Text == mode;
            pb.Invalidate();
        }
    }

    private void ShowGainHelp()
    {
        string text =
            "1. Stand still in game and aim at a wall.\n" +
            "2. Hold your aim key and watch the view move.\n" +
            "3. Overshoots = lower Gain. Crawls = raise Gain.\n\n" +
            "Start at 55 and change 5 at a time.";

        MessageBox.Show(text, "Gain calibration", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void BuildAimRecoil(Control t)
    {
        var card = C(t, 30, 8, 720, 300);

        var on = new Toggle
        {
            Location = new Point(20, 16),
            Size = new Size(44, 22),
            Checked = settings.AimRecoil
        };
        on.CheckedChanged += (_, _) =>
        {
            settings.AimRecoil = on.Checked;
            settings.Save();
            if (settings.AimRecoil) Aim.Start();
        };
        card.Controls.Add(on);

        L(card, "Recoil compensation", 74, 18, 300, 20, 9.5f, Theme.Text, true);
        L(card, "Pulls the mouse down while you fire.", 74, 36, 400, 16, 7.5f, Theme.Muted);

        Stepper(card, 20, 64, "Strength %", () => settings.AimRecoilStrength,
            v => settings.AimRecoilStrength = v, 0, 100, 10);

        L(card, "Weapon", 300, 66, 100, 18, 9, Theme.Text, true);
        aimWeaponChips.Clear();

        string[] guns = { "AR", "SMG", "DMR", "Sniper" };
        for (int i = 0; i < guns.Length; i++)
        {
            string g = guns[i];
            var b = new PillButton
            {
                Text = g,
                Location = new Point(300 + i * 82, 86),
                Size = new Size(76, 26),
                Selected = settings.AimWeapon == g
            };
            b.Click += (_, _) => SetAimWeapon(g);
            aimWeaponChips.Add(b);
            card.Controls.Add(b);
        }

        L(card, "AR 2.1 / SMG 2.6 / DMR 1.5 / Sniper 3.4 counts per tick.",
            20, 130, 680, 20, 7.5f, Theme.Muted);
        L(card, "Raise the strength until the muzzle stays on the wall. Vertical only.",
            20, 152, 680, 20, 7.5f, Theme.Muted);
    }

    private void SetAimWeapon(string gun)
    {
        settings.AimWeapon = gun;
        settings.Save();

        foreach (var c in aimWeaponChips)
        {
            c.Selected = c.Text == gun;
            c.Invalidate();
        }
    }

    private void BuildAimTest(Control t)
    {
        var drill = new AimDrill
        {
            Location = new Point(30, 8),
            Size = new Size(430, 250)
        };
        t.Controls.Add(drill);

        string start = aimRuns.Count == 0 ? "No runs yet." : string.Join("\n", aimRuns);
        aimDrillStats = L(t, start, 480, 8, 270, 120, 8.5f, Theme.Muted);

        B(t, "Begin drill", 480, 130, 130, 30, drill.Begin, primary: true);
        B(t, "Clear", 620, 130, 130, 30, ClearAimRuns);

        drill.Finished += AddAimRun;

        L(t, "Compare runs. Use it for DPI, gain and deadzone.",
            30, 266, 720, 20, 7.5f, Theme.Muted);
    }

    private void ClearAimRuns()
    {
        aimRuns.Clear();
        if (aimDrillStats != null && !aimDrillStats.IsDisposed) aimDrillStats.Text = "No runs yet.";
    }

    private void AddAimRun(string result)
    {
        aimRuns.Insert(0, result);
        if (aimRuns.Count > 5) aimRuns.RemoveAt(aimRuns.Count - 1);
        if (aimDrillStats != null && !aimDrillStats.IsDisposed) aimDrillStats.Text = string.Join("\n", aimRuns);
    }

    private void PumpAim()
    {
        RefreshAimCross();
        if (currentPage != PgAim) return;

        if (aimPreview != null && !aimPreview.IsDisposed) aimPreview.Invalidate();

        var snap = Aim.Snapshot;
        if (aimStatus == null || aimStatus.IsDisposed) return;

        aimStatus.ForeColor = snap.Locked ? Theme.Good : Theme.Muted;
        aimStatus.Text = BuildAimStatus(snap);
    }

    private static string BuildAimStatus(AimSnapshot snap)
    {
        if (!snap.Emulator) return "no emulator window - open your emulator";

        string text = snap.Locked ? "LOCKED - " + snap.Status : snap.Status;
        if (snap.KeyHeld) text += "\nkey held";
        return text;
    }

    private void RefreshAimCross()
    {
        if (!settings.AimCrosshair)
        {
            CloseAimCross();
            return;
        }
        if (aimCross != null && !aimCross.IsDisposed) return;

        foreach (string name in BoostEngine.EmulatorNames)
        {
            var list = Process.GetProcessesByName(name);
            if (list.Length == 0) continue;

            var proc = list[0];
            for (int i = 1; i < list.Length; i++) list[i].Dispose();

            using (proc)
            {
                var hwnd = EmulatorWindows.FindMainWindow(proc);
                if (hwnd == IntPtr.Zero) continue;

                aimCross = new CrosshairForm(hwnd, settings);
                aimCross.Show();
                return;
            }
        }
    }

    private void CloseAimCross()
    {
        try { aimCross?.Close(); } catch { }
        aimCross = null;
    }

    private void Stepper(Control parent, int x, int y, string title, Func<int> get, Action<int> set, int min, int max, int step)
    {
        L(parent, title, x, y + 5, 120, 18, 8, Theme.Muted);

        var val = L(parent, get().ToString(), x + 124, y + 5, 44, 18, 8.5f,
            Theme.Text, true, ContentAlignment.MiddleCenter);

        B(parent, "-", x + 170, y, 24, 24, () => Bump(set, val, get, min, max, -step));
        B(parent, "+", x + 198, y, 24, 24, () => Bump(set, val, get, min, max, step));
    }

    private void Bump(Action<int> set, Label val, Func<int> get, int min, int max, int delta)
    {
        set(Math.Clamp(get() + delta, min, max));
        val.Text = get().ToString();
        settings.Save();
    }

    private void DisposeAim()
    {
        aimUi.Stop();
        CloseAimCross();
        aim?.Dispose();
        aim = null;
    }
}
