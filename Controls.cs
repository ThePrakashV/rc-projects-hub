using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RcGui;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(30, 41, 66);
    public static readonly Color Panel = Color.FromArgb(38, 52, 82);
    public static readonly Color Card = Color.FromArgb(24, 33, 54);
    public static readonly Color Cyan = Color.FromArgb(0, 229, 255);
    public static readonly Color Text = Color.FromArgb(225, 232, 245);
    public static readonly Color Dim = Color.FromArgb(120, 140, 175);
    public static readonly Color Green = Color.FromArgb(0, 230, 70);
    public static readonly Color Red = Color.FromArgb(235, 40, 40);

    public static void Centered(Graphics g, string text, Font f, Color c, RectangleF r)
    {
        using var br = new SolidBrush(c);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, f, br, r, sf);
    }

    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Max(0, Math.Min(1, t));
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
}

/// <summary>Double-buffered base control + 60fps smoothing timer.</summary>
public abstract class GuiControl : Control
{
    private readonly System.Windows.Forms.Timer _t = new() { Interval = 16 };

    protected GuiControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Panel;
        _t.Tick += (s, e) => { if (Step()) Invalidate(); };
        if (!DesignMode) _t.Start();
    }

    /// <summary>Return true if something changed and a repaint is needed.</summary>
    protected virtual bool Step() => false;

    protected static double Lerp(double cur, double target, double k = 0.25)
    {
        double d = target - cur;
        return Math.Abs(d) < 0.02 ? target : cur + d * k;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _t.Dispose();
        base.Dispose(disposing);
    }
}

// ───────────────────────── Joystick ─────────────────────────
public class JoystickControl : GuiControl
{
    public string Title { get; set; } = "Joystick";
    /// <summary>false = value perusa irundha knob mela pogum. Opposite aana true pannunga.</summary>
    public bool InvertY { get; set; } = false;
    public bool InvertX { get; set; } = false;

    private int _rawX = 512, _rawY = 512;
    private double _tx = 512, _ty = 512, _cx = 512, _cy = 512;

    public void SetValue(int x, int y)
    {
        _rawX = x; _rawY = y;
        _tx = Math.Max(0, Math.Min(1023, x));
        _ty = Math.Max(0, Math.Min(1023, y));
    }

    protected override bool Step()
    {
        double nx = Lerp(_cx, _tx), ny = Lerp(_cy, _ty);
        bool ch = nx != _cx || ny != _cy;
        _cx = nx; _cy = ny;
        return ch;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        const int titleH = 28, footH = 28;
        float size = Math.Min(Width - 30, Height - titleH - footH - 10);
        if (size < 60) return;
        float r = size / 2f;
        float cx = Width / 2f, cy = titleH + (Height - titleH - footH) / 2f;

        using (var f = new Font("Segoe UI", 12, FontStyle.Bold))
            Theme.Centered(g, Title, f, Theme.Text, new RectangleF(0, 2, Width, titleH));

        // glow
        for (int i = 3; i >= 1; i--)
        {
            using var gp = new Pen(Color.FromArgb(18 * i, Theme.Cyan), 6 + i * 5);
            g.DrawEllipse(gp, cx - r, cy - r, 2 * r, 2 * r);
        }
        using (var b = new SolidBrush(Theme.Card)) g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r);
        using (var ring = new Pen(Theme.Cyan, 5)) g.DrawEllipse(ring, cx - r, cy - r, 2 * r, 2 * r);

        // crosshair
        using (var cp = new Pen(Color.FromArgb(50, Theme.Cyan), 1))
        {
            g.DrawLine(cp, cx - r + 8, cy, cx + r - 8, cy);
            g.DrawLine(cp, cx, cy - r + 8, cx, cy + r - 8);
        }

        // direction chevrons
        using (var ap = new Pen(Color.FromArgb(160, Theme.Cyan), 2.5f))
        {
            float a = r * 0.82f, s = r * 0.06f;
            g.DrawLines(ap, new[] { new PointF(cx - s, cy - a + s), new PointF(cx, cy - a), new PointF(cx + s, cy - a + s) });
            g.DrawLines(ap, new[] { new PointF(cx - s, cy + a - s), new PointF(cx, cy + a), new PointF(cx + s, cy + a - s) });
            g.DrawLines(ap, new[] { new PointF(cx - a + s, cy - s), new PointF(cx - a, cy), new PointF(cx - a + s, cy + s) });
            g.DrawLines(ap, new[] { new PointF(cx + a - s, cy - s), new PointF(cx + a, cy), new PointF(cx + a - s, cy + s) });
        }

        // knob
        float max = r * 0.45f, kr = r * 0.36f;
        float dx = (float)((_cx - 511.5) / 511.5) * max;
        float dy = (float)((_cy - 511.5) / 511.5) * max;
        if (InvertX) dx = -dx;
        if (!InvertY) dy = -dy;
        float kx = cx + dx, ky = cy + dy;

        using (var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
            g.FillEllipse(sh, kx - kr + 4, ky - kr + 8, 2 * kr, 2 * kr);
        var kRect = new RectangleF(kx - kr, ky - kr, 2 * kr, 2 * kr);
        using (var kb = new LinearGradientBrush(kRect, Color.FromArgb(125, 165, 235), Color.FromArgb(55, 85, 145), 60f))
            g.FillEllipse(kb, kRect);
        using (var kp = new Pen(Theme.Cyan, 2.5f))
            g.DrawEllipse(kp, kx - kr * 0.4f, ky - kr * 0.4f, kr * 0.8f, kr * 0.8f);

        using (var f = new Font("Consolas", 10.5f, FontStyle.Bold))
            Theme.Centered(g, $"X: {_rawX,4}    Y: {_rawY,4}", f, Theme.Cyan, new RectangleF(0, Height - footH, Width, footH));
    }
}

// ───────────────────────── Toggle switch ─────────────────────────
public class ToggleSwitch : GuiControl
{
    public string Title { get; set; } = "Toggle";
    private bool _checked;
    private double _pos;   // 0..1 animation position

    public bool Checked
    {
        get => _checked;
        set { _checked = value; Invalidate(); }
    }

    protected override bool Step()
    {
        double n = Lerp(_pos, _checked ? 1 : 0, 0.3);
        bool ch = n != _pos;
        _pos = n;
        return ch;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        const int footH = 26;
        float w = Math.Min(Width - 20, 110), h = w * 0.46f;
        float x = (Width - w) / 2f, y = (Height - footH - h) / 2f;

        var offC = Color.FromArgb(125, 150, 185);
        var onC = Color.FromArgb(250, 90, 140);
        var c = Theme.Mix(offC, onC, _pos);

        using (var path = Pill(x, y, w, h))
        {
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
            using (var p = new Pen(Theme.Mix(Color.FromArgb(160, 185, 220), Color.FromArgb(235, 70, 120), _pos), 3)) g.DrawPath(p, path);
        }

        float pad = 4, kd = h - 2 * pad;
        float kx = x + pad + (float)_pos * (w - 2 * pad - kd);
        using (var sh = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(sh, kx + 1, y + pad + 2, kd, kd);
        using (var kb = new SolidBrush(Color.White)) g.FillEllipse(kb, kx, y + pad, kd, kd);

        using var f = new Font("Segoe UI", 11, FontStyle.Bold);
        Theme.Centered(g, $"{Title}: {(_checked ? "ON" : "OFF")}", f,
            _checked ? Color.FromArgb(110, 160, 255) : Color.FromArgb(255, 205, 60),
            new RectangleF(0, Height - footH, Width, footH));
    }

    private static GraphicsPath Pill(float x, float y, float w, float h)
    {
        var p = new GraphicsPath();
        p.AddArc(x, y, h, h, 90, 180);
        p.AddArc(x + w - h, y, h, h, 270, 180);
        p.CloseFigure();
        return p;
    }
}

// ───────────────────────── Push button indicator ─────────────────────────
public class OnOffButton : GuiControl
{
    public string Title { get; set; } = "Button";
    private bool _on;
    public bool On { get => _on; set { if (_on != value) { _on = value; Invalidate(); } } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        const int footH = 26;
        float d = Math.Min(Width - 10, Height - footH - 6);
        if (d < 30) return;
        float x = (Width - d) / 2f, y = (Height - footH - d) / 2f;
        var rect = new RectangleF(x, y, d, d);

        using (var b = new LinearGradientBrush(rect, Color.FromArgb(235, 235, 240), Color.FromArgb(120, 125, 135), 45f))
            g.FillEllipse(b, rect);
        using (var p = new Pen(Color.FromArgb(90, 95, 105), 2)) g.DrawEllipse(p, rect);

        var ringC = _on ? Theme.Green : Theme.Red;
        float inset = d * 0.1f;
        using (var gl = new Pen(Color.FromArgb(60, ringC), d * 0.12f))
            g.DrawEllipse(gl, x + inset, y + inset, d - 2 * inset, d - 2 * inset);
        using (var rp = new Pen(ringC, d * 0.07f))
            g.DrawEllipse(rp, x + inset, y + inset, d - 2 * inset, d - 2 * inset);

        using (var f = new Font("Segoe UI", Math.Max(9, d * 0.24f), FontStyle.Bold))
            Theme.Centered(g, _on ? "ON" : "OFF", f, Color.FromArgb(25, 25, 30), rect);

        using var tf = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        Theme.Centered(g, Title, tf, Theme.Text, new RectangleF(0, Height - footH, Width, footH));
    }
}

// ───────────────────────── Speedometer / gauge (0-100) ─────────────────────────
public class GaugeControl : GuiControl
{
    public string Title { get; set; } = "Gauge";
    private int _raw;
    private double _target, _cur;

    /// <summary>Potentiometer raw 0-1023 -> 0-100</summary>
    public void SetRaw(int raw)
    {
        _raw = Math.Max(0, Math.Min(1023, raw));
        _target = _raw * 100.0 / 1023.0;
    }

    protected override bool Step()
    {
        double n = Lerp(_cur, _target, 0.2);
        bool ch = n != _cur;
        _cur = n;
        return ch;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        const int footH = 28;
        float size = Math.Min(Width - 20, Height - footH - 10);
        if (size < 80) return;
        float r = size / 2f - 8;
        float cx = Width / 2f, cy = (Height - footH) / 2f;
        var arcRect = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);

        using (var face = new SolidBrush(Theme.Card)) g.FillEllipse(face, cx - r - 8, cy - r - 8, 2 * r + 16, 2 * r + 16);

        // track + red zone (last 20%) + progress
        using (var tp = new Pen(Color.FromArgb(70, 90, 130), 10)) g.DrawArc(tp, arcRect, 135, 270);
        using (var rp = new Pen(Color.FromArgb(200, 235, 90, 90), 10)) g.DrawArc(rp, arcRect, 135 + 270 * 0.8f, 270 * 0.2f);
        float sweep = (float)(270 * _cur / 100.0);
        if (sweep > 0.5f)
            using (var pp = new Pen(Theme.Cyan, 10)) g.DrawArc(pp, arcRect, 135, sweep);

        // ticks + numbers
        using var nf = new Font("Segoe UI", 8.5f);
        using var tickP = new Pen(Theme.Text, 2);
        for (int i = 0; i <= 10; i++)
        {
            double a = (135 + 270 * i / 10.0) * Math.PI / 180;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            g.DrawLine(tickP, cx + c * (r - 14), cy + s * (r - 14), cx + c * (r - 24), cy + s * (r - 24));
            Theme.Centered(g, (i * 10).ToString(), nf, Theme.Dim,
                new RectangleF(cx + c * (r - 40) - 16, cy + s * (r - 40) - 10, 32, 20));
        }

        // needle
        double na = (135 + 270 * _cur / 100.0) * Math.PI / 180;
        float nx = cx + (float)Math.Cos(na) * (r - 30), ny = cy + (float)Math.Sin(na) * (r - 30);
        using (var np = new Pen(Color.FromArgb(235, 240, 250), 4) { EndCap = LineCap.Triangle })
            g.DrawLine(np, cx, cy, nx, ny);
        using (var hub = new SolidBrush(Theme.Cyan)) g.FillEllipse(hub, cx - 8, cy - 8, 16, 16);

        // value
        using (var vf = new Font("Segoe UI", 15, FontStyle.Bold))
            Theme.Centered(g, $"{_cur:0}", vf, Theme.Text, new RectangleF(cx - 40, cy + r * 0.35f, 80, 28));

        using var tf = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        Theme.Centered(g, $"{Title}  (raw {_raw})", tf, Theme.Text, new RectangleF(0, Height - footH, Width, footH));
    }
}

// ───────────────────────── Artificial horizon (roll / pitch) ─────────────────────────
public class AttitudeIndicator : GuiControl
{
    /// <summary>Roll/pitch direction thappa irundha inga true pannunga.</summary>
    public bool InvertRoll { get; set; } = false;
    public bool InvertPitch { get; set; } = false;

    private double _tRoll, _tPitch, _roll, _pitch;
    private int _rawRoll, _rawPitch;

    public void SetAngles(int roll, int pitch)
    {
        _rawRoll = roll; _rawPitch = pitch;
        _tRoll = InvertRoll ? -roll : roll;
        _tPitch = InvertPitch ? -pitch : pitch;
        _tPitch = Math.Max(-45, Math.Min(45, _tPitch));
    }

    protected override bool Step()
    {
        double nr = Lerp(_roll, _tRoll, 0.25), np = Lerp(_pitch, _tPitch, 0.25);
        bool ch = nr != _roll || np != _pitch;
        _roll = nr; _pitch = np;
        return ch;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        float size = Math.Min(Width, Height) - 70;
        if (size < 100) return;
        float r = size / 2f;
        float cx = Width / 2f, cy = Height / 2f;

        // horizon (clipped to circle)
        var state = g.Save();
        using (var clip = new GraphicsPath())
        {
            clip.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
            g.SetClip(clip);
        }
        g.TranslateTransform(cx, cy);
        g.RotateTransform((float)-_roll);

        float ppd = r / 40f;                 // pixels per pitch degree
        float off = (float)_pitch * ppd;     // nose up -> horizon moves down
        using (var sky = new SolidBrush(Color.FromArgb(60, 105, 225))) g.FillRectangle(sky, -3 * r, -4 * r, 6 * r, 4 * r + off);
        using (var gnd = new SolidBrush(Color.FromArgb(139, 69, 19))) g.FillRectangle(gnd, -3 * r, off, 6 * r, 4 * r);
        using (var hl = new Pen(Color.White, 3)) g.DrawLine(hl, -3 * r, off, 3 * r, off);

        using (var lp = new Pen(Color.White, 2))
        using (var lf = new Font("Segoe UI", 8))
        {
            for (int d = -20; d <= 20; d += 5)
            {
                if (d == 0) continue;
                float y = off - d * ppd;
                float half = (d % 10 == 0) ? r * 0.30f : r * 0.16f;
                g.DrawLine(lp, -half, y, half, y);
                if (d % 10 == 0) g.DrawString(d.ToString(), lf, Brushes.White, half + 4, y - 8);
            }
        }
        g.Restore(state);

        // outer ring
        using (var op = new Pen(Color.Black, 2)) g.DrawEllipse(op, cx - r, cy - r, 2 * r, 2 * r);

        // roll scale -90 .. 90
        using (var tp = new Pen(Color.White, 3))
        using (var sf = new Font("Segoe UI", 8))
        {
            for (int a = -90; a <= 90; a += 15)
            {
                double rad = (a - 90) * Math.PI / 180;
                float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
                g.DrawLine(tp, cx + c * r, cy + s * r, cx + c * (r + 10), cy + s * (r + 10));
                Theme.Centered(g, a.ToString(), sf, Theme.Text, new RectangleF(cx + c * (r + 24) - 16, cy + s * (r + 24) - 8, 32, 16));
            }
        }

        // fixed aircraft symbol (orange)
        using (var ob = new SolidBrush(Color.Orange))
        {
            g.FillRectangle(ob, cx - r * 0.55f, cy - 3, r * 0.4f, 6);
            g.FillRectangle(ob, cx + r * 0.15f, cy - 3, r * 0.4f, 6);
            g.FillEllipse(ob, cx - 4, cy - 4, 8, 8);
        }
        using (var tri = new Pen(Color.Orange, 3))
        {
            float ty = cy - r + 4;
            g.DrawPolygon(tri, new[] { new PointF(cx, ty), new PointF(cx - 9, ty + 16), new PointF(cx + 9, ty + 16) });
        }

        using var bf = new Font("Segoe UI", 12, FontStyle.Bold);
        g.DrawString($"ROLL\n{_rawRoll}°", bf, Brushes.White, 8, Height - 48);
        using var sfm = new StringFormat { Alignment = StringAlignment.Far };
        g.DrawString($"PITCH\n{_rawPitch}°", bf, Brushes.White, new RectangleF(0, Height - 48, Width - 8, 48), sfm);
    }
}

// ───────────────────────── Status LED ─────────────────────────
public class StatusLed : GuiControl
{
    private bool _on;
    public bool On { get => _on; set { if (_on != value) { _on = value; Invalidate(); } } }

    public StatusLed() { Size = new Size(30, 30); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        var c = _on ? Theme.Green : Theme.Red;
        float d = Math.Min(Width, Height) - 8;
        float x = (Width - d) / 2f, y = (Height - d) / 2f;
        using (var gl = new SolidBrush(Color.FromArgb(70, c))) g.FillEllipse(gl, x - 4, y - 4, d + 8, d + 8);
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y, d, d);
        using (var hi = new SolidBrush(Color.FromArgb(120, Color.White))) g.FillEllipse(hi, x + d * 0.2f, y + d * 0.15f, d * 0.3f, d * 0.25f);
        using (var p = new Pen(Color.FromArgb(40, 40, 40), 2)) g.DrawEllipse(p, x, y, d, d);
    }
}
