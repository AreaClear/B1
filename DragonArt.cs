using System.Drawing.Drawing2D;

namespace ZufeiBooster;

/// <summary>Ember dragon backdrop for the limited edition theme. Procedural, no image files.</summary>
internal static class DragonArt
{
    public static void Silhouette(Graphics g, int w, int h, float phase)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var body = new List<(PointF p, float r)>();
        for (float s = 0; s <= 1f; s += 0.014f)
        {
            float x = w * 1.02f - s * w * 0.72f;
            float y = h * 0.10f + (float)Math.Sin(s * 4.6f + phase) * h * 0.16f + s * h * 0.62f;
            body.Add((new PointF(x, y), Math.Max(2.5f, 30f - s * 25f)));
        }

        using (var glow = new SolidBrush(Color.FromArgb(26, Theme.Accent)))
            foreach (var b in body)
                g.FillEllipse(glow, b.p.X - b.r * 1.9f, b.p.Y - b.r * 1.9f, b.r * 3.8f, b.r * 3.8f);

        using (var fill = new SolidBrush(Color.FromArgb(58, Theme.Accent)))
            foreach (var b in body)
                g.FillEllipse(fill, b.p.X - b.r, b.p.Y - b.r, b.r * 2, b.r * 2);

        using (var core = new SolidBrush(Color.FromArgb(34, Theme.AccentHi)))
            foreach (var b in body)
                g.FillEllipse(core, b.p.X - b.r * 0.5f, b.p.Y - b.r * 0.5f, b.r, b.r);

        using (var spike = new SolidBrush(Color.FromArgb(52, Theme.AccentHi)))
            for (int i = 4; i < body.Count - 2; i += 7)
            {
                var (p, r) = body[i];
                g.FillPolygon(spike, new[]
                {
                    new PointF(p.X - r * 0.6f, p.Y),
                    new PointF(p.X, p.Y - r * 1.7f),
                    new PointF(p.X + r * 0.6f, p.Y)
                });
            }

        var head = body[0];
        float hr = head.r * 1.25f;

        using (var headFill = new SolidBrush(Color.FromArgb(72, Theme.Accent)))
            g.FillEllipse(headFill, head.p.X - hr, head.p.Y - hr, hr * 2, hr * 2);

        using (var horn = new Pen(Color.FromArgb(95, Theme.AccentHi), 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(horn, head.p.X + hr * 0.4f, head.p.Y - hr * 0.7f, head.p.X + hr * 1.9f, head.p.Y - hr * 1.7f);
            g.DrawLine(horn, head.p.X - hr * 0.3f, head.p.Y - hr * 0.8f, head.p.X + hr * 0.5f, head.p.Y - hr * 2.1f);
        }

        using (var eye = new SolidBrush(Color.FromArgb(200, Theme.AccentHi)))
            g.FillEllipse(eye, head.p.X - hr * 0.15f, head.p.Y - hr * 0.30f, hr * 0.42f, hr * 0.42f);

        using (var snout = new Pen(Color.FromArgb(80, Theme.Accent), 2f))
            g.DrawLine(snout, head.p.X + hr * 0.75f, head.p.Y + hr * 0.15f, head.p.X + hr * 1.7f, head.p.Y + hr * 0.45f);
    }

    public static void Embers(Graphics g, List<(float x, float y, float vy, float size, int alpha)> embers)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var e in embers)
        {
            using var b = new SolidBrush(Color.FromArgb(Math.Clamp(e.alpha, 10, 200), Theme.AccentHi));
            g.FillEllipse(b, e.x, e.y, e.size, e.size);
        }
    }
}
