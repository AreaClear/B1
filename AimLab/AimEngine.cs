using System.Diagnostics;
using ZufeiBooster.Overlay;

namespace ZufeiBooster.AimLab;

internal sealed class AimSnapshot
{
    public List<Bar> Bars = new();
    public PointF? Head;
    public PointF? Target;
    public string Status = "";
    public bool Emulator, KeyHeld, Locked;
}

/// <summary>Capture -> detect -> steer. Runs on its own thread, never touches the game process.</summary>
internal sealed class AimEngine : IDisposable
{
    public const int OutSize = 200;

    private readonly AppSettings s;
    private readonly ScreenGrabber grabber = new();
    private readonly object gate = new();
    private readonly Random rng = new();
    private AimSnapshot snap = new();
    private Thread? worker;
    private volatile bool running;
    private PointF? lastTarget;
    private DateTime lastSeen = DateTime.MinValue;

    public AimEngine(AppSettings settings) => s = settings;

    public bool Running => running;
    public object FrameGate => gate;
    public Bitmap? Frame => grabber.Frame;
    public AimSnapshot Snapshot { get { lock (gate) return snap; } }

    public void Start()
    {
        if (running) return;
        running = true;
        InputSender.HighRes(true);
        worker = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
        worker.Start();
    }

    public void Stop()
    {
        running = false;
        try { worker?.Join(700); } catch { }
        worker = null;
        InputSender.HighRes(false);
    }

    public void Dispose() { Stop(); grabber.Dispose(); }

    private void Loop()
    {
        var sw = new Stopwatch();
        while (running)
        {
            sw.Restart();
            try { Tick(); } catch { }
            int wait = 1000 / Math.Clamp(s.AimHz, 15, 120) - (int)sw.ElapsedMilliseconds;
            if (wait > 0) Thread.Sleep(wait);
        }
    }

    private void Tick()
    {
        var result = new AimSnapshot();

        var hwnd = FindWindow();
        if (hwnd == IntPtr.Zero) { Publish(result); return; }
        result.Emulator = true;

        if (!EmulatorWindows.GetBounds(hwnd, out var rect) || rect.Width < 200) { Publish(result); return; }

        int roi = Math.Clamp(s.AimFov, 120, 600);
        var center = new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);

        bool ok;
        lock (gate)
        {
            ok = grabber.Grab(center, roi, OutSize);
            if (ok) result.Bars = Detector.Find(grabber.Frame!);
        }
        if (!ok) { result.Status = "capture failed"; Publish(result); return; }

        double scale = (double)roi / OutSize;
        var mid = new PointF(OutSize / 2f, OutSize / 2f);

        Bar? best = null;
        double bestBias = double.MaxValue;
        foreach (var b in result.Bars)
        {
            var head = b.Head(s.AimHeadMul);
            double dist = Math.Sqrt(Math.Pow(head.X - mid.X, 2) + Math.Pow(head.Y - mid.Y, 2));
            if (dist > OutSize * 0.5) continue;
            double bias = lastTarget is PointF lt && Math.Abs(lt.X - head.X) < 30 && Math.Abs(lt.Y - head.Y) < 30
                ? dist * 0.55 : dist;
            if (bias < bestBias) { bestBias = bias; best = b; }
        }

        result.KeyHeld = InputSender.Down(s.AimKeyVk);

        if (best is Bar bar)
        {
            var head = bar.Head(s.AimHeadMul);
            result.Head = head;
            result.Target = head;
            result.Locked = true;
            lastTarget = head;
            lastSeen = DateTime.UtcNow;

            if (s.AimAssist && result.KeyHeld) Steer(head, mid, scale);
            result.Status = $"target {bestBias:0}px";
        }
        else if ((DateTime.UtcNow - lastSeen).TotalMilliseconds < 150 && lastTarget is PointF keep)
        {
            result.Target = keep;
            result.Status = "holding last target";
        }
        else result.Status = result.Bars.Count == 0 ? "no red bar in view" : "bar outside range";

        RecoilTick();
        Publish(result);
    }

    private void Steer(PointF head, PointF mid, double scale)
    {
        double dx = (head.X - mid.X) * scale;
        double dy = (head.Y - mid.Y) * scale;
        if (Math.Abs(dx) < s.AimDeadzone && Math.Abs(dy) < s.AimDeadzone) return;

        double strength = Math.Clamp(s.AimStrength, 1, 100) / 100.0;
        double dt = 1.0 / Math.Clamp(s.AimHz, 15, 120);
        double k = s.AimMode == "Lock" ? 1 : 1 - Math.Exp(-dt / (0.42 / strength));

        double sx = Math.Clamp(dx * k, -s.AimMaxStep, s.AimMaxStep);
        double sy = Math.Clamp(dy * k, -s.AimMaxStep, s.AimMaxStep);
        sx *= 1 + (rng.NextDouble() - 0.5) * 0.06;
        sy *= 1 + (rng.NextDouble() - 0.5) * 0.06;

        int mx = (int)Math.Round(sx * s.AimGain);
        int my = (int)Math.Round(sy * s.AimGain);
        if (mx == 0 && my == 0) return;
        InputSender.Move(mx, my);
    }

    private void RecoilTick()
    {
        if (!s.AimRecoil || !InputSender.Down(0x01)) return;
        double mult = Math.Clamp(s.AimRecoilStrength, 0, 100) / 100.0;
        double baseY = s.AimWeapon switch { "SMG" => 2.6, "DMR" => 1.5, "Sniper" => 3.4, _ => 2.1 };
        int y = (int)Math.Round(baseY * mult * (0.85 + rng.NextDouble() * 0.3));
        int x = rng.NextDouble() < 0.35 ? rng.Next(3) - 1 : 0;
        if (y > 0) InputSender.Move(x, y);
    }

    private void Publish(AimSnapshot r) { lock (gate) snap = r; }

    private static IntPtr FindWindow()
    {
        foreach (string name in BoostEngine.EmulatorNames)
        {
            var list = Process.GetProcessesByName(name);
            if (list.Length == 0) continue;
            var p = list[0];
            for (int i = 1; i < list.Length; i++) list[i].Dispose();
            using (p)
            {
                var h = EmulatorWindows.FindMainWindow(p);
                if (h != IntPtr.Zero) return h;
            }
        }
        return IntPtr.Zero;
    }
}