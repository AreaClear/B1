namespace ZufeiBooster.AimLab;

internal sealed class AimPreview : Control
{
    private readonly AimEngine engine;

    public AimPreview(AimEngine e)
    {
        engine = e;
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        Size = new Size(200, 200);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        var snap = engine.Snapshot;

        lock (engine.FrameGate)
        {
            var f = engine.Frame;
            if (f != null) g.DrawImage(f, new Rectangle(0, 0, Width, Height));
        }

        float k = Width / (float)AimEngine.OutSize;

        using (var pen = new Pen(Color.FromArgb(220, Theme.AccentHi), 1f))
            foreach (var b in snap.Bars)
                g.DrawRectangle(pen, b.X * k, b.Y * k, b.W * k, b.H * k);

        if (snap.Head is PointF h)
        {
            using var pen = new Pen(Theme.Good, 1.5f);
            float hx = h.X * k, hy = h.Y * k;
            g.DrawEllipse(pen, hx - 4, hy - 4, 8, 8);
            g.DrawLine(pen, hx - 9, hy, hx + 9, hy);
            g.DrawLine(pen, hx, hy - 9, hx, hy + 9);
        }

        using (var pen = new Pen(Theme.Danger, 1.5f))
        {
            float cx = Width / 2f, cy = Height / 2f;
            g.DrawLine(pen, cx - 6, cy, cx + 6, cy);
            g.DrawLine(pen, cx, cy - 6, cx, cy + 6);
        }
    }
}