using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;

namespace RcGui;

/// <summary>
/// pH scale gauge (0-14): semicircle with 15 colour bands (red = acidic, green = neutral, purple = alkaline),
/// Acidic / Neutral / Alkaline labels, animated needle and digital readout.
/// </summary>
public class PhGauge : GuiControl
{
    public string Title { get; set; } = "pH METER";

    private const int Bands = 15;   // pH 0..14, each band is centred on its integer value

    private static readonly Color[] BandColors =
    {
        Color.FromArgb(255, 70, 80),   // 0
        Color.FromArgb(255, 110, 60),  // 1
        Color.FromArgb(255, 160, 40),  // 2
        Color.FromArgb(255, 215, 30),  // 3
        Color.FromArgb(200, 230, 50),  // 4
        Color.FromArgb(150, 215, 70),  // 5
        Color.FromArgb(90, 200, 90),   // 6
        Color.FromArgb(50, 180, 90),   // 7
        Color.FromArgb(40, 185, 130),  // 8
        Color.FromArgb(40, 200, 200),  // 9
        Color.FromArgb(60, 150, 220),  // 10
        Color.FromArgb(60, 110, 220),  // 11
        Color.FromArgb(70, 80, 200),   // 12
        Color.FromArgb(90, 60, 170),   // 13
        Color.FromArgb(80, 40, 150),   // 14
    };

    private double _value;
    private double _cur = 7;
    private bool _hasValue;

    public void SetValue(double v)
    {
        _value = Math.Max(0, Math.Min(14, v));
        _hasValue = true;
        Invalidate();
    }

    public void Clear()
    {
        _hasValue = false;
        Invalidate();
    }

    protected override bool Step()
    {
        if (!_hasValue) return false;
        double n = Lerp(_cur, _value, 0.15);
        bool ch = n != _cur;
        _cur = n;
        return ch;
    }

    private static double Frac(double ph) => (ph + 0.5) / Bands;

    private static string StatusText(double v) => v < 6.5 ? "Acidic" : (v <= 7.5 ? "Neutral" : "Alkaline");

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        const int titleH = 30, footH = 84;
        float r = Math.Min((Width - 90) / 2f, Height - footH - titleH - 44);
        if (r < 60) return;
        float cx = Width / 2f, cy = Height - footH;

        // title
        using (var tf = new Font("Segoe UI", 12, FontStyle.Bold))
            Theme.Centered(g, Title, tf, Theme.Text, new RectangleF(0, 2, Width, titleH));

        // ring bands (outer light ring + inner dark ring), clipped above the baseline
        float rm = r * 0.78f, ri = r * 0.52f;
        var outer = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
        var mid = new RectangleF(cx - rm, cy - rm, 2 * rm, 2 * rm);
        var inner = new RectangleF(cx - ri, cy - ri, 2 * ri, 2 * ri);
        float sweep = 180f / Bands;

        g.SetClip(new RectangleF(0, 0, Width, cy));
        for (int i = 0; i < Bands; i++)
        {
            float start = 180 + i * sweep;
            float sw = i < Bands - 1 ? sweep + 0.4f : sweep;   // tiny overlap = no hairline gaps
            using var b1 = new SolidBrush(BandColors[i]);
            g.FillPie(b1, outer, start, sw);
        }
        for (int i = 0; i < Bands; i++)
        {
            float start = 180 + i * sweep;
            float sw = i < Bands - 1 ? sweep + 0.4f : sweep;
            using var b2 = new SolidBrush(Theme.Mix(BandColors[i], Color.Black, 0.3));
            g.FillPie(b2, mid, start, sw);
        }
        using (var cut = new SolidBrush(Theme.Card)) g.FillEllipse(cut, inner);
        g.ResetClip();

        // numbers 0..14 on the outer ring
        using (var nf = new Font("Segoe UI", 10, FontStyle.Bold))
        {
            for (int i = 0; i < Bands; i++)
            {
                double a = (180 + sweep * (i + 0.5)) * Math.PI / 180;
                float px = cx + (float)Math.Cos(a) * r * 0.89f;
                float py = cy + (float)Math.Sin(a) * r * 0.89f;
                Color tc = i <= 9 ? Color.FromArgb(25, 25, 30) : Color.White;
                Theme.Centered(g, i.ToString(), nf, tc, new RectangleF(px - 14, py - 10, 28, 20));
            }
        }

        // Acidic / Neutral / Alkaline arcs + rotated labels
        DrawZone(g, cx, cy, r, "Acidic", -0.5, 6.5);
        DrawZone(g, cx, cy, r, "Neutral", 6.5, 7.5);
        DrawZone(g, cx, cy, r, "Alkaline", 7.5, 14.5);

        // needle
        if (_hasValue)
        {
            double a = (180 + 180 * Frac(_cur)) * Math.PI / 180;
            float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
            float nx = cx + dx * r * 0.76f, ny = cy + dy * r * 0.76f;
            float px = -dy * 9, py = dx * 9;
            var pts = new[] { new PointF(cx + px, cy + py), new PointF(nx, ny), new PointF(cx - px, cy - py) };
            using (var nb = new SolidBrush(Color.FromArgb(240, 245, 255))) g.FillPolygon(nb, pts);
            using (var np = new Pen(Color.FromArgb(20, 20, 25), 2)) g.DrawPolygon(np, pts);
        }
        using (var hub = new SolidBrush(Theme.Cyan)) g.FillEllipse(hub, cx - 9, cy - 9, 18, 18);

        // digital readout + status
        int band = Math.Clamp((int)Math.Round(_value), 0, 14);
        Color vc = _hasValue ? BandColors[band] : Theme.Cyan;
        float bw = Math.Min(Width - 30, 240), bh = 44;
        var box = new RectangleF((Width - bw) / 2f, Height - footH + 4, bw, bh);
        using (var bb = new SolidBrush(Color.FromArgb(10, 16, 30))) g.FillRectangle(bb, box);
        using (var bp = new Pen(Theme.Cyan, 2)) g.DrawRectangle(bp, box.X, box.Y, box.Width, box.Height);

        string valueText = _hasValue ? _value.ToString("F2", CultureInfo.InvariantCulture) + " pH" : "--";
        using (var vf = new Font("Consolas", 20, FontStyle.Bold))
            Theme.Centered(g, valueText, vf, vc, box);

        string status = _hasValue ? StatusText(_value) : "No data";
        using (var sf = new Font("Segoe UI", 12, FontStyle.Bold))
            Theme.Centered(g, status, sf, _hasValue ? vc : Theme.Dim, new RectangleF(0, box.Bottom + 2, Width, 26));
    }

    private static void DrawZone(Graphics g, float cx, float cy, float r, string text, double phFrom, double phTo)
    {
        float f0 = (float)Frac(phFrom), f1 = (float)Frac(phTo);
        float ra = r + 10;
        using (var pen = new Pen(Theme.Dim, 2))
            g.DrawArc(pen, cx - ra, cy - ra, 2 * ra, 2 * ra, 180 + 180 * f0 + 1, 180 * (f1 - f0) - 2);

        // label at the middle of the zone, rotated to follow the arc
        float theta = 180 + 180 * (f0 + f1) / 2f;
        double rad = theta * Math.PI / 180;
        float lr = r + 28;
        float px = cx + (float)Math.Cos(rad) * lr, py = cy + (float)Math.Sin(rad) * lr;

        var st = g.Save();
        g.TranslateTransform(px, py);
        g.RotateTransform(theta - 270);
        using (var f = new Font("Segoe UI", 12, FontStyle.Bold))
            Theme.Centered(g, text, f, Theme.Text, new RectangleF(-60, -12, 120, 24));
        g.Restore(st);
    }
}
