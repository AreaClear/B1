using System.Diagnostics;
using System.Drawing.Drawing2D;
using ZufeiBooster.AimLab;
using ZufeiBooster.Overlay;

namespace ZufeiBooster;

public sealed partial class MainForm
{
    private AimEngine? aim;
    private AimPreview? aimPreview;
    private CrosshairForm? aimCross;
    private Panel? aimCrossPreview;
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

        string[] names = { "TUNE", "ASSIST", "RECOIL", "CROSS", "TEST" };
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
        BuildAimCross(aimTabs[3]);
        BuildAimTest(aimTabs[4]);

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

    // ---------------- TUNE ----------------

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

    // ---------------- ASSIST ----------------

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

        L(t, "Aim key (hold to pull)", 250, 268, 200, 18, 8, Theme.Muted);

        string[] keys = { "Alt", "Ctrl", "Shift", "M4", "M5" };
        int[] codes = { 0x12, 0x11, 0x10, 0x05, 0x06 };
        for (int i = 0; i < keys.Length; i++)
        {
            string label = keys[i];
            int code = codes[i];
            var b = new PillButton
            {
                Text = label,
                Location = new Point(430 + i * 62, 264),
                Size = new Size(56, 26),
                Selected = settings.AimKeyVk == code
            };
            b.Click += (_, _) => SetAimKey(t, code);
            t.Controls.Add(b);
        }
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

    private void SetAimKey(Control t, int code)
    {
        settings.AimKeyVk = code;
        settings.Save();

        foreach (Control c in t.Controls)
        {
            if (c is not PillButton pb) continue;
            if (pb.Text != "Alt" && pb.Text != "Ctrl" && pb.Text != "Shift" && pb.Text != "M4" && pb.Text != "M5") continue;
            pb.Selected = KeyCode(pb.Text) == code;
            pb.Invalidate();
        }
    }

    private static int KeyCode(string label)
    {
        if (label == "Ctrl") return 0x11;
        if (label == "Shift") return 0x10;
        if (label == "M4") return 0x05;
        if (label == "M5") return 0x06;
        return 0x12;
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

    // ---------------- RECOIL ----------------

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

    // ---------------- CROSS ----------------

    private void BuildAimCross(Control t)
    {
        var prev = new Panel
        {
            Location = new Point(30, 8),
            Size = new Size(200, 200),
            BackColor = Theme.Bg
        };
        prev.Paint += (_, e) => PaintCrossPreview(e.Graphics, prev.ClientSize);
        t.Controls.Add(prev);
        aimCrossPreview = prev;

        L(t, "Crosshair overlay", 250, 14, 200, 18, 9.5f, Theme.Text, true);
        L(t, "Sits on the emulator, click-through", 250, 32, 240, 16, 7.5f, Theme.Muted);

        var on = new Toggle
        {
            Location = new Point(250, 52),
            Size = new Size(44, 22),
            Checked = settings.AimCrosshair
        };
        on.CheckedChanged += (_, _) =>
        {
            settings.AimCrosshair = on.Checked;
            settings.Save();
            RefreshAimCross();
            if (aimCrossPreview != null && !aimCrossPreview.IsDisposed) aimCrossPreview.Invalidate();
        };
        t.Controls.Add(on);
        L(t, "Show", 300, 54, 120, 18, 8.5f, Theme.Muted);

        L(t, "Style", 250, 88, 46, 18, 8, Theme.Muted);
        string[] styles = { "Cross", "Dot", "Circle", "T" };
        for (int i = 0; i < styles.Length; i++)
        {
            string st = styles[i];
            var b = new PillButton
            {
                Text = st,
                Location = new Point(250 + i * 60, 106),
                Size = new Size(56, 24),
                Selected = settings.AimCrossStyle == st
            };
            b.Click += (_, _) => SetCross(t, true, st);
            t.Controls.Add(b);
        }

        L(t, "Colour", 500, 88, 60, 18, 8, Theme.Muted);
        string[] cols = { "Green", "Red", "Cyan", "White", "Yellow" };
        for (int i = 0; i < cols.Length; i++)
        {
            string cl = cols[i];
            var sw = new Swatch
            {
                Tint = CrossTint(cl),
                Tag = cl,
                Selected = settings.AimCrossColor == cl,
                Location = new Point(500 + i * 34, 100),
                Size = new Size(30, 30)
            };
            sw.Click += (_, _) => SetCross(t, false, cl);
            t.Controls.Add(sw);
        }

        Stepper(t, 250, 140, "Size", () => settings.AimCrossSize, v => settings.AimCrossSize = v, 4, 60, 2);
        Stepper(t, 480, 140, "Gap", () => settings.AimCrossGap, v => settings.AimCrossGap = v, 0, 30, 1);
        Stepper(t, 250, 170, "Thickness", () => settings.AimCrossThick, v => settings.AimCrossThick = v, 1, 8, 1);
        Stepper(t, 480, 170, "Opacity %", () => settings.AimCrossOpacity, v => settings.AimCrossOpacity = v, 20, 100, 10);

        L(t, "Position", 250, 204, 100, 18, 8, Theme.Muted);
        B(t, "<", 250, 222, 26, 24, () => NudgeCross(-4, 0));
        B(t, "^", 280, 222, 26, 24, () => NudgeCross(0, -4));
        B(t, "v", 310, 222, 26, 24, () => NudgeCross(0, 4));
        B(t, ">", 340, 222, 26, 24, () => NudgeCross(4, 0));
        B(t, "Reset", 374, 222, 70, 24, () => NudgeCross(-settings.AimCrossOffX, -settings.AimCrossOffY));

        L(t, "If the emulator HUD pushes the aim point off centre, nudge it back.",
            250, 254, 460, 20, 7.5f, Theme.Muted);
        L(t, "Keep thickness 2 and opacity 80 for a clean dot.",
            250, 274, 460, 20, 7.5f, Theme.Muted);
    }

    private static Color CrossTint(string name)
    {
        if (name == "Red") return Color.FromArgb(235, 80, 95);
        if (name == "Cyan") return Color.FromArgb(80, 225, 245);
        if (name == "White") return Color.White;
        if (name == "Yellow") return Color.FromArgb(250, 220, 90);
        return Color.FromArgb(80, 220, 140);
    }

    private void SetCross(Control t, bool style, string value)
    {
        if (style) settings.AimCrossStyle = value;
        else settings.AimCrossColor = value;
        settings.Save();

        foreach (Control c in t.Controls)
        {
            if (c is PillButton pb && IsStyle(pb.Text))
            {
                pb.Selected = pb.Text == settings.AimCrossStyle;
                pb.Invalidate();
            }
            if (c is Swatch sw && sw.Tag is string name)
            {
                sw.Selected = name == settings.AimCrossColor;
                sw.Invalidate();
            }
        }

        if (aimCrossPreview != null && !aimCrossPreview.IsDisposed) aimCrossPreview.Invalidate();
    }

    private static bool IsStyle(string text)
    {
        return text == "Cross" || text == "Dot" || text == "Circle" || text == "T";
    }

    private void NudgeCross(int dx, int dy)
    {
        settings.AimCrossOffX = Math.Clamp(settings.AimCrossOffX + dx, -200, 200);
        settings.AimCrossOffY = Math.Clamp(settings.AimCrossOffY + dy, -200, 200);
        settings.Save();
        if (aimCrossPreview != null && !aimCrossPreview.IsDisposed) aimCrossPreview.Invalidate();
    }

    private void PaintCrossPreview(Graphics g, Size size)
    {
        g.Clear(Theme.Bg);

        using (var grid = new Pen(Color.FromArgb(38, Theme.Border)))
        {
            for (int x = 0; x < size.Width; x += 25) g.DrawLine(grid, x, 0, x, size.Height);
            for (int y = 0; y < size.Height; y += 25) g.DrawLine(grid, 0, y, size.Width, y);
        }

        using (var border = new Pen(Theme.Border))
            g.DrawRectangle(border, 0, 0, size.Width - 1, size.Height - 1);

        g.SmoothingMode = SmoothingMode.AntiAlias;

        float cx = size.Width / 2f + settings.AimCrossOffX * 0.6f;
        float cy = size.Height / 2f + settings.AimCrossOffY * 0.6f;

        Color c = CrossTint(settings.AimCrossColor);
        c = Color.FromArgb(Math.Clamp(settings.AimCrossOpacity, 20, 100) * 255 / 100, c);

        int thick = Math.Max(1, settings.AimCrossThick);
        int sz = Math.Clamp(settings.AimCrossSize, 4, 60);
        int gap = Math.Clamp(settings.AimCrossGap, 0, 30);

        using var pen = new Pen(c, thick);

        if (settings.AimCrossStyle == "Dot")
        {
            using var b = new SolidBrush(c);
            g.FillEllipse(b, cx - thick, cy - thick, thick * 2, thick * 2);
            return;
        }

        g.DrawLine(pen, cx - gap - sz, cy, cx - gap, cy);
        g.DrawLine(pen, cx + gap, cy, cx + gap + sz, cy);
        g.DrawLine(pen, cx, cy - gap - sz, cx, cy - gap);
        if (settings.AimCrossStyle != "T") g.DrawLine(pen, cx, cy + gap, cx, cy + gap + sz);
        if (settings.AimCrossStyle == "Circle") g.DrawEllipse(pen, cx - sz / 2f, cy - sz / 2f, sz, sz);
    }

    // ---------------- TEST ----------------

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

    // ---------------- live pump ----------------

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

        if (aimCrossPreview != null && !aimCrossPreview.IsDisposed) aimCrossPreview.Invalidate();
    }

    private void DisposeAim()
    {
        aimUi.Stop();
        CloseAimCross();
        aim?.Dispose();
        aim = null;
    }
}
