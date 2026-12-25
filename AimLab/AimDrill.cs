namespace ZufeiBooster.AimLab;

/// <summary>20 second click drill. Real measurements, nothing simulated.</summary>
internal sealed class AimDrill : Control
{
    private readonly Random rng = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 50 };
    private PointF target;
    private bool active;
    private DateTime started, spawn;
    private int hits, misses;
    private double totalMs;

    public event Action<string>? Finished;

    public AimDrill()
    {
        DoubleBuffered = true;
        BackColor = Theme.Surface;
        Size = new Size(420, 250);
        Cursor = Cursors.Cross;
        timer.Tick += (_, _) => { if (active && (DateTime.UtcNow - started).TotalSeconds >= 20) End(); };
    }

    public void Begin()
    {
        hits = 0; misses = 0; totalMs = 0;
        active = true;
        started = DateTime.UtcNow;
        Spawn();
        timer.Start();
        Invalidate();
    }

    private void Spawn()
    {
        target = new PointF(30 + (float)rng.NextDouble() * Math.Max(1, Width - 60),
                            30 + (float)rng.NextDouble() * Math.Max(1, Height - 60));
        spawn = DateTime.UtcNow;
        Invalidate();
    }

    private void End()
    {
        active = false;
        timer.Stop();
        double acc = hits + misses == 0 ? 0 : 100.0 * hits / (hits + misses);
        double avg = hits == 0 ? 0 : totalMs / hits;
        Finished?.Invoke($"Hits {hits} · Misses {misses} · Accuracy {acc:0}% · Avg {avg:0} ms");
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!active) return;

        double dist = Math.Sqrt(Math.Pow(e.X - target.X, 2) + Math.Pow(e.Y - target.Y, 2));
        if (dist <= 22)
        {
            hits++;
            totalMs += (DateTime.UtcNow - spawn).TotalMilliseconds;
        }
        else misses++;

        Spawn();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Surface);

        if (active)
        {
            using var b = new SolidBrush(Color.FromArgb(200, Theme.Accent));
            g.FillEllipse(b, target.X - 16, target.Y - 16, 32, 32);
            using var pen = new Pen(Theme.AccentHi, 1.5f);
            g.DrawEllipse(pen, target.X - 22, target.Y - 22, 44, 44);
        }
        else
        {
            using var f = new Font("Segoe UI", 10f, FontStyle.Bold);
            using var b = new SolidBrush(Theme.Muted);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Press Begin, then click the circles for 20 seconds.", f, b, ClientRectangle, sf);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Stop(); timer.Dispose(); }
        base.Dispose(disposing);
    }
}