using System.Drawing.Imaging;

namespace ZufeiBooster.AimLab;

internal readonly struct Bar
{
    public readonly int X, Y, W, H;
    public Bar(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
    public int CenterX => X + W / 2;
    public PointF Head(double mul) => new(CenterX, Y - (float)(W * mul));
}

internal static class Detector
{
    /// <summary>Finds red enemy health bars and returns their boxes.</summary>
    public static List<Bar> Find(Bitmap bmp)
    {
        var bars = new List<Bar>();
        int w = bmp.Width, h = bmp.Height;
        BitmapData? d = null;

        try
        {
            d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            unsafe
            {
                byte* p0 = (byte*)d.Scan0;
                int stride = d.Stride;
                var rows = new List<(int y, int x1, int x2)>();

                for (int y = 2; y < h - 2; y += 2)
                {
                    byte* row = p0 + y * stride;
                    int run = -1;
                    for (int x = 2; x < w - 2; x += 2)
                    {
                        byte* px = row + x * 4;
                        bool red = px[2] > 115 && px[2] > px[1] * 1.55 && px[2] > px[0] * 1.55;
                        if (red && run < 0) run = x;
                        else if (!red && run >= 0) { if (x - run >= 12) rows.Add((y, run, x)); run = -1; }
                    }
                    if (run >= 0 && w - 2 - run >= 12) rows.Add((y, run, w - 2));
                }

                var used = new bool[rows.Count];
                for (int i = 0; i < rows.Count; i++)
                {
                    if (used[i]) continue;
                    var a = rows[i];
                    int x1 = a.x1, x2 = a.x2, top = a.y, bottom = a.y;
                    used[i] = true;

                    for (int j = i + 1; j < rows.Count; j++)
                    {
                        if (used[j]) continue;
                        var b = rows[j];
                        if (b.y - bottom > 8) break;
                        int overlap = Math.Min(x2, b.x2) - Math.Max(x1, b.x1);
                        if (overlap < Math.Min(x2 - x1, b.x2 - b.x1) * 0.5) continue;
                        used[j] = true;
                        x1 = Math.Min(x1, b.x1); x2 = Math.Max(x2, b.x2);
                        bottom = Math.Max(bottom, b.y);
                    }

                    int bw = x2 - x1, bh = bottom - top + 2;
                    if (bw < 16 || bw > 190 || bh > bw) continue;
                    bars.Add(new Bar(x1, top, bw, bh));
                }
            }
        }
        catch { }
        finally { if (d != null) try { bmp.UnlockBits(d); } catch { } }

        return bars;
    }
}