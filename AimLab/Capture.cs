using System.Drawing.Drawing2D;

namespace ZufeiBooster.AimLab;

/// <summary>Grabs a small screen region around the crosshair. Works with Direct3D emulators.</summary>
internal sealed class ScreenGrabber : IDisposable
{
    private Bitmap? full;
    private Graphics? fullG;
    private Bitmap? small;
    private Graphics? smallG;

    public Bitmap? Frame => small;

    private void Ensure(int size)
    {
        if (small != null && small.Width == size) return;
        Dispose();
        full = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        fullG = Graphics.FromImage(full);
        small = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        smallG = Graphics.FromImage(small);
        smallG.InterpolationMode = InterpolationMode.Bilinear;
        smallG.PixelOffsetMode = PixelOffsetMode.HighSpeed;
    }

    public bool Grab(Point center, int roi, int size)
    {
        try
        {
            Ensure(size);
            var screen = SystemInformation.VirtualScreen;
            int srcX = center.X - roi / 2, srcY = center.Y - roi / 2;
            srcX = Math.Clamp(srcX, screen.Left, Math.Max(screen.Left, screen.Right - roi));
            srcY = Math.Clamp(srcY, screen.Top, Math.Max(screen.Top, screen.Bottom - roi));

            fullG!.CopyFromScreen(srcX, srcY, 0, 0, new Size(roi, roi), CopyPixelOperation.SourceCopy);
            smallG!.DrawImage(full!, 0, 0, size, size);
            return true;
        }
        catch { return false; }
    }

    public void Dispose()
    {
        smallG?.Dispose(); fullG?.Dispose();
        small?.Dispose(); full?.Dispose();
        smallG = null; fullG = null; small = null; full = null;
    }
}