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
        var p = NewPage(PgAim, "AimLab", "Head tracking, recoil control and crosshair - all from this panel");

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
            var tab = new Page { Location = new Point(0, 96), Size = new Size(780, 334), Visible = false };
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
            var dot = L(card, "●", 16, y + 2, 18, 18, 10, Theme.Muted);
            L(card, hc.Title, 40, y, 200, 18, 9, Theme.Text, true);
            L(card, hc.Sub, 40, y + 18, 200, 16, 7.5f, Theme.Muted);

            var state = dot;
            void Paint()
            {
                bool ok = hc.IsFixed();
                state.ForeColor = ok ? Theme.Good : Theme.Danger;
            }
            Paint();

            B(card, "Fix", 250, y + 4, 50, 26, () => { hc.Fix(); Paint(); }, primary: true);
            B(card, "Undo", 306, y + 4, 58, 26, () => { hc.Revert(); Paint(); });
        }

        var sens = C(t, 420, 8, 330, 244);
        L(sens, "Sensitivity builder", 16, 10, 300, 20, 9.5f, Theme.Text, true);
        L(sens, "Starting point. Tune in game after applying.", 16, 28, 300, 16, 7.5f, Theme.Muted);

        Stepper(sens, 16, 48, "Mouse DPI", () => settings.AimDpi, v => settings.AimDpi = v, 200, 3200, 100);
        Stepper(sens, 16, 78, "cm / 360°", () => settings.AimCm360, v => settings.AimCm360 = v, 10, 60, 5);
        Stepper(sens, 16, 108, "Calibration K", () => settings.AimK, v => settings.AimK = v, 200000, 8000000, 100000);

        var outLbl = L(sens, "", 16, 140, 300, 60, 8.5f, Theme.AccentHi, true);

        void Compute()
        {
            double baseSens = Math.Clamp(Math.Round(settings.AimK / (settings.AimDpi * (double)settings.AimCm360)), 20, 200);
            int S = (int)baseSens;
            outLbl.Text =
                $"General {S}   Red Dot {R(S, 0.90)}   2x {R(S, 0.80)}\n" +
                $"4x {R(S, 0.65)}   AWM {R(S, 0.50)}   Free Look {R(S, 1.25)}";
        }
        Compute();

        B(sens, "Compute", 16, 202, 140, 30, Compute, primary: true);
        B(sens, "Copy", 164, 202, 140, 30, () =>
        {
            Clipboard.SetText(outLbl.Text.Replace("\n", "  "));
            MessageBox.Show("Cop
