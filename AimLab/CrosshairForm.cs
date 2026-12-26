using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using ZufeiBooster.Overlay;

namespace ZufeiBooster.AimLab;

internal sealed class CrosshairForm : Form
{
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private static readonly IntPtr HwndTopMost = new(-1);
    private const uint NOSIZE = 0x1, NOMOVE = 0x2, NOACTIVATE = 0x10;

    private readonly IntPtr target;
    private readonly AppSettings s;
    private readonly System.Windows.Forms.Timer tick = new() { Interval = 120 };

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00080000 | 0x00000020 | 0x00000080 | 0x08000000;
            return cp;
        }
    }

    public CrosshairForm(IntPtr target, AppSettings settings)
    {
        this.target = target;
        s = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(0, 0, 1);
        TransparencyKey = Color.FromArgb(0, 0, 1);
        DoubleBuffered = true;
        Size = new Size(180, 180);
        tick.Tick += (_, _) => Follow();
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Follow(); tick.Start(); }

    private void Follow()
    {
        if (!EmulatorWindows.IsAlive(target)) { if (Visible) Hide(); return; }
        if (!Visible) Show();
        if (!EmulatorWindows.GetBounds(target, out var r)) return;

        double scale = EmulatorWindows.SystemScale;
        int cx = r.Left + r.Width / 2 + s.AimCrossOffX;
        int cy = r.Top + r.Height / 2 + s.AimCrossOffY;
        Location = new Point((int)(cx / scale) - Width / 2, (int)(cy / scale) - Height / 2);
        SetWindowPos(Handle, HwndTopMost, 0, 0, 0, 0, NOSIZE | NOMOVE | NOACTIVATE);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color c = CrossColor();
        int a = Math.Clamp(s.AimCrossOpacity, 20, 100);
        c = Color.FromArgb(a * 255 / 100, c);

        int thick = Math.Max(1, s.AimCrossThick);
        using var pen = new Pen(c, thick);
        float cx = Width / 2f, cy = Height / 2f;
        int size = Math.Clamp(s.AimCrossSize, 4, 60), gap = Math.Clamp(s.AimCrossGap, 0, 30);

        if (s.AimCrossStyle == "Dot")
        {
            using var b = new SolidBrush(c);
            g.FillEllipse(b, cx - thick, cy - thick, thick * 2, thick * 2);
            return;
        }

        g.DrawLine(pen, cx - gap - size, cy, cx - gap, cy);
        g.DrawLine(pen, cx + gap, cy, cx + gap + size, cy);
        g.DrawLine(pen, cx, cy - gap - size, cx, cy - gap);
        if (s.AimCrossStyle != "T") g.DrawLine(pen, cx, cy + gap, cx, cy + gap + size);
        if (s.AimCrossStyle == "Circle") g.DrawEllipse(pen, cx - size / 2f, cy - size / 2f, size, size);
    }

    private Color CrossColor() => s.AimCrossColor switch
    {
        "Red" => Color.FromArgb(235, 80, 95),
        "Cyan" => Color.FromArgb(80, 225, 245),
        "White" => Color.White,
        "Yellow" => Color.FromArgb(250, 220, 90),
        _ => Color.FromArgb(80, 220, 140),
    };

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        tick.Stop(); tick.Dispose();
        base.OnFormClosed(e);
    }
}
