using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;

namespace RcGui;

/// <summary>One coloured band on the gauge arc (From..To in sensor units).</summary>
public record Zone(double From, double To, Color Color, string Label);

/// <summary>
/// Reusable sensor gauge: 270 degree arc, colour zones, needle, digital readout and status text.
/// Min/Max/Unit/Zones maathi ethana sensor ku venaalum use pannalaam.
/// </summary>
public class SensorGauge : GuiControl
{
    public string Title { get; set; } = "Sensor";
    public string Unit { get; set; } = "";
    public double Min { get; set; } = 0;
    public double Max { get; set; } = 100;
    public int Decimals { get; set; } = 1;
    public int TickSegments { get; set; } = 5;
    public List<Zone> Zones { get; } = new();

    private double _value;
    private bool _hasValue;
    private double _curPct, _targetPct;

    public void SetValue(double v)
    {
        _value = v;
        _hasValue = true;
        _targetPct = Fraction(v) * 100.0;
        Invalidate();
    }

    public void Clear()
    {
        _hasValue = false;
        _targetPct = 0;
        Invalidate();
    }

    protected override bool Step()
    {
        double n = Lerp(_curPct, _targetPct, 0.15);
        bool ch = n != _curPct;
        _curPct = n;
        return ch;
    }

    private double Fraction(double v)
    {
        double span = Max - Min;
        if (span <= 0) return 0;
        return Math.Max(0, Math.Min(1, (v - Min) / span));
    }

    private Zone CurrentZone()
    {
        if (!_hasValue) return null;
        foreach (var z in Zones)
            if (_value >= z.From && _value <= z.To) return z;
        return null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        const int titleH = 30, footH = 84;
        float size = Math.Min(Width - 20, Height - titleH - footH - 6);
        if (size < 90) return;
        float r = size / 2f - 12;
        float cx = Width / 2f, cy = titleH + (Height - titleH - footH) / 2f;
        var arcRect = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);

        // title
        using (var tf = new Font("Segoe UI", 12, FontStyle.Bold))
            Theme.Centered(g, Title, tf, Theme.Text, new RectangleF(0, 2, Width, titleH));

        // dial face
        using (var face = new SolidBrush(Theme.Card))
            g.FillEllipse(face, cx - r - 14, cy - r - 14, 2 * r + 28, 2 * r + 28);
        using (var rim = new Pen(Theme.Cyan, 3))
            g.DrawEllipse(rim, cx - r - 14, cy - r - 14, 2 * r + 28, 2 * r + 28);

        // track + colour zones
        using (var track = new Pen(Color.FromArgb(70, 90, 130), 14))
            g.DrawArc(track, arcRect, 135, 270);
        foreach (var z in Zones)
        {
            float a0 = (float)Fraction(z.From), a1 = (float)Fraction(z.To);
            if (a1 <= a0) continue;
            using var zp = new Pen(z.Color, 14);
            g.DrawArc(zp, arcRect, 135 + 270 * a0, 270 * (a1 - a0));
        }

        // ticks + numbers
        using (var nf = new Font("Segoe UI", 9, FontStyle.Bold))
        using (var tickP = new Pen(Theme.Text, 2))
        {
            int seg = Math.Max(1, TickSegments);
            for (int i = 0; i <= seg; i++)
            {
                double frac = i / (double)seg;
                double a = (135 + 270 * frac) * Math.PI / 180;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                g.DrawLine(tickP, cx + c * (r - 12), cy + s * (r - 12), cx + c * (r - 22), cy + s * (r - 22));
                double tv = Min + (Max - Min) * frac;
                Theme.Centered(g, tv.ToString("0.##", CultureInfo.InvariantCulture), nf, Theme.Text,
                    new RectangleF(cx + c * (r - 40) - 20, cy + s * (r - 40) - 10, 40, 20));
            }
        }

        // needle + hub
        double na = (135 + 270 * _curPct / 100.0) * Math.PI / 180;
        float nx = cx + (float)Math.Cos(na) * (r - 28), ny = cy + (float)Math.Sin(na) * (r - 28);
        using (var np = new Pen(Color.FromArgb(235, 240, 250), 4) { EndCap = LineCap.Triangle })
            g.DrawLine(np, cx, cy, nx, ny);
        using (var hub = new SolidBrush(Theme.Cyan)) g.FillEllipse(hub, cx - 8, cy - 8, 16, 16);

        // digital readout
        var zone = CurrentZone();
        Color zc = zone?.Color ?? Theme.Cyan;
        float bw = Math.Min(Width - 30, 240), bh = 44;
        var box = new RectangleF((Width - bw) / 2f, Height - footH + 4, bw, bh);
        using (var bb = new SolidBrush(Color.FromArgb(10, 16, 30))) g.FillRectangle(bb, box);
        using (var bp = new Pen(Theme.Cyan, 2)) g.DrawRectangle(bp, box.X, box.Y, box.Width, box.Height);

        string valueText = _hasValue
            ? _value.ToString("F" + Decimals, CultureInfo.InvariantCulture) + " " + Unit
            : "--";
        using (var vf = new Font("Consolas", 20, FontStyle.Bold))
            Theme.Centered(g, valueText, vf, zc, box);

        // status text
        string status = !_hasValue ? "No data" : (zone?.Label ?? "");
        using (var sf = new Font("Segoe UI", 12, FontStyle.Bold))
            Theme.Centered(g, status, sf, _hasValue ? zc : Theme.Dim,
                new RectangleF(0, box.Bottom + 2, Width, 26));
    }
}
