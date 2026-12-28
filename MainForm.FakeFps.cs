using System.Diagnostics;
using ZufeiBooster.Overlay;

namespace ZufeiBooster;

public sealed partial class MainForm
{
    private const string Credit = "\uA1C8\uA6D8\uA9B6\uA9B6\uA52A\uD81A\uDEE0\uA9B2\uA9B2";

    private readonly FakeFpsEngine fakeFps = new();
    private FpsOverlayForm? fakeOverlay;
    private Toggle? fakeToggle, fakeOverlayToggle, fakeHookToggle;
    private Label? fakeStatus;
    private readonly List<PillButton> factorButtons = new();
    private static readonly int[] Factors = { 3, 5, 8, 12 };
    private int fakeFactor = 8;
    private int fakeOffX = 14, fakeOffY = 40;
    private bool fakeBusy;
    private bool fakeStarting;
    private readonly System.Windows.Forms.Timer fakeWatch = new() { Interval = 6000 };

    private void BuildFakeFps(Page p)
    {
        var card = C(p, 30, 368, 720, 46);

        fakeToggle = new Toggle { Location = new Point(14, 12), Size = new Size(44, 22) };
        fakeToggle.CheckedChanged += (_, _) => Safe(ToggleFakeFpsAsync);
        card.Controls.Add(fakeToggle);
        L(card, "In-game FPS", 60, 15, 92, 16, 8, Theme.Text, true);

        for (int i = 0; i < Factors.Length; i++)
        {
            int f = Factors[i];
            var b = new PillButton { Text = f + "x", Location = new Point(154 + i * 28, 12), Size = new Size(26, 22) };
            b.Click += (_, _) => SetFactor(f);
            factorButtons.Add(b);
            card.Controls.Add(b);
        }

        fakeHookToggle = new Toggle { Location = new Point(270, 12), Size = new Size(44, 22), Checked = settings.FakeFpsHook };
        fakeHookToggle.CheckedChanged += (_, _) =>
        {
            settings.FakeFpsHook = fakeHookToggle!.Checked;
            settings.Save();
            if (fakeFps.Mode != FakeFpsMode.Off) Safe(RestartFakeAsync);
        };
        card.Controls.Add(fakeHookToggle);
        L(card, "Hook", 318, 15, 34, 16, 8, Theme.Muted);

        fakeOverlayToggle = new Toggle { Location = new Point(356, 12), Size = new Size(44, 22) };
        fakeOverlayToggle.CheckedChanged += (_, _) =>
        {
            settings.FakeFpsOverlay = fakeOverlayToggle!.Checked;
            settings.Save();
            if (fakeFps.Mode != FakeFpsMode.Off) Safe(RestartFakeAsync);
        };
        card.Controls.Add(fakeOverlayToggle);
        L(card, "Overlay", 404, 15, 48, 16, 8, Theme.Muted);

        L(card, "Pos", 454, 15, 26, 16, 8, Theme.Muted);
        AddNudge(card, "<", 484, 12, () => Nudge(-6, 0));
        AddNudge(card, ">", 504, 12, () => Nudge(6, 0));
        AddNudge(card, "^", 524, 12, () => Nudge(0, -4));
        AddNudge(card, "v", 544, 12, () => Nudge(0, 4));

        B(card, "Setup", 568, 12, 50, 22, () => Safe(RunFakeSetup));

        fakeStatus = L(card, "Off", 624, 15, 86, 16, 7.5f, Theme.Muted, true);

        fakeFactor = ClampFactor(settings.FakeFpsFactor);
        fakeOffX = Math.Clamp(settings.FakeFpsOffX, 0, 600);
        fakeOffY = Math.Clamp(settings.FakeFpsOffY, 0, 600);
        fakeOverlayToggle.Checked = settings.FakeFpsOverlay;
        PaintFactors();

        fakeWatch.Tick += (_, _) => WatchFake();
        fakeWatch.Start();

        FormClosed += async (_, _) =>
        {
            fakeWatch.Stop();
            fakeOverlay?.Close();
            fakeFps.Stop();
            await FridaFps.StopAsync();
        };

        if (settings.FakeFps) fakeToggle.Checked = true;
    }

    private void AddNudge(Control parent, string text, int x, int y, Action act)
    {
        var b = new PillButton { Text = text, Location = new Point(x, y), Size = new Size(18, 22) };
        b.Click += (_, _) => act();
        parent.Controls.Add(b);
    }

    private static int ClampFactor(int f) => Factors.Contains(f) ? f : 8;

    private void PaintFactors()
    {
        for (int i = 0; i < Factors.Length; i++)
        {
            if (i >= factorButtons.Count) break;
            factorButtons[i].Selected = Factors[i] == fakeFactor;
            factorButtons[i].Invalidate();
        }
    }

    private void SetFactor(int f)
    {
        fakeFactor = f;
        settings.FakeFpsFactor = f;
        settings.Save();
        PaintFactors();
        if (fakeFps.Mode != FakeFpsMode.Off) Safe(RestartFakeAsync);
    }

    private void Nudge(int dx, int dy)
    {
        fakeOffX = Math.Clamp(fakeOffX + dx, 0, 600);
        fakeOffY = Math.Clamp(fakeOffY + dy, 0, 600);
        settings.FakeFpsOffX = fakeOffX;
        settings.FakeFpsOffY = fakeOffY;
        settings.Save();
        fakeOverlay?.SetOffset(new Point(fakeOffX, fakeOffY));
    }

    private void Say(string text)
    {
        if (fakeStatus is not null && !fakeStatus.IsDisposed) fakeStatus.Text = text;
    }

    private async Task RunFakeSetup()
    {
        if (fakeBusy) return;
        fakeBusy = true;
        try
        {
            var (ok, msg) = await FridaFps.SetupAsync(Say);
            Say(ok ? "Ready" : "Setup failed");
            MessageBox.Show(msg, "Fake FPS setup", MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally { fakeBusy = false; }
    }

    private async Task ToggleFakeFpsAsync()
    {
        if (fakeBusy) return;
        fakeBusy = true;
        try
        {
            if (fakeToggle?.Checked != true) { await StopFakeFpsAsync(); return; }
            await StartFakeFpsAsync();
        }
        finally { fakeBusy = false; }
    }

    private async Task RestartFakeAsync()
    {
        if (fakeBusy) return;
        fakeBusy = true;
        try
        {
            await StopFakeFpsAsync();
            if (fakeToggle?.Checked == true) await StartFakeFpsAsync();
        }
        finally { fakeBusy = false; }
    }

    private async Task<bool> StartFakeFpsAsync()
    {
        if (fakeStarting) return FridaFps.Running;
        fakeStarting = true;
        try
        {
            bool ok = false;
            string msg = "overlay only";

            if (settings.FakeFpsHook)
            {
                Say("Connecting...");
                var r = await FridaFps.StartAsync(fakeFactor, Say);
                ok = r.ok;
                msg = r.msg;
            }

            Say(ok ? "x" + fakeFactor : msg);
            if (settings.FakeFpsOverlay) AttachOverlay();
            fakeFps.Start(ok ? FakeFpsMode.Scale : FakeFpsMode.Synthetic, 120,
                () => (int)fps.Current().fps, fakeFactor);
            settings.FakeFps = true;
            settings.Save();
            return ok;
        }
        finally { fakeStarting = false; }
    }

    private async Task StopFakeFpsAsync()
    {
        fakeOverlay?.Close();
        fakeOverlay?.Dispose();
        fakeOverlay = null;
        fakeFps.Stop();
        await FridaFps.StopAsync();
        await Task.Delay(150);
        Say("Off");
        settings.FakeFps = false;
        settings.Save();
    }

    private void AttachOverlay()
    {
        using var proc = FindEmulatorProcess();
        if (proc is null) return;
        var hwnd = EmulatorWindows.FindMainWindow(proc);
        if (hwnd == IntPtr.Zero) return;
        fakeOverlay?.Close();
        fakeOverlay = new FpsOverlayForm(hwnd, fakeFps, new Point(fakeOffX, fakeOffY), true);
        fakeOverlay.Show();
    }

    private void WatchFake()
    {
        if (fakeToggle?.Checked != true) return;
        if (settings.FakeFpsOverlay && fakeFps.Mode != FakeFpsMode.Off && fakeOverlay is null) AttachOverlay();
        if (fakeBusy || fakeStarting) return;
        if (settings.FakeFpsHook && FridaFps.Running) return;
        Safe(StartFakeFpsAsync);
    }

    private void UpdateFakeFpsLabels()
    {
        if (!settings.FakeFpsOverlay || fakeFps.Mode == FakeFpsMode.Off) return;
        int v = fakeFps.Current;
        if (v <= 0) return;
        monFps.Text = v + " FPS";
        monFrame.Text = "simulated";
        monFpsStatus.Text = "Fake FPS on - x" + fakeFactor;
    }

    private static Process? FindEmulatorProcess()
    {
        foreach (string name in FpsTargets)
        {
            var list = Process.GetProcessesByName(name);
            if (list.Length == 0) continue;
            var keep = list[0];
            for (int i = 1; i < list.Length; i++) list[i].Dispose();
            return keep;
        }
        return null;
    }
}
