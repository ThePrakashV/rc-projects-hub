namespace RcGui;

/// <summary>Home page: company logo display (project select panna munnadi idhu dhaan kaattum).</summary>
public class HomePanel : Panel
{
    private readonly PictureBox _pic = new()
    {
        Dock = DockStyle.Fill,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.White
    };

    public HomePanel()
    {
        BackColor = Color.White;
        Controls.Add(_pic);

        // Company name below the logo
        Controls.Add(new Label
        {
            Text = "PRO-VIRTUAL TECHNOLOGY AUTOMATIONS PRIVATE LIMITED",
            Dock = DockStyle.Bottom,
            Height = 80,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            ForeColor = Color.FromArgb(38, 52, 82),
            BackColor = Color.White
        });

        // PNG romba perusu (5160x5412) so oru dhadava mattum shrink panrom, memory save aagum
        string logoPath = Path.Combine(AppContext.BaseDirectory, "logo_pro_vt.png");
        if (File.Exists(logoPath))
        {
            try
            {
                using var src = Image.FromFile(logoPath);
                int h = 700;
                int w = Math.Max(1, src.Width * h / src.Height);
                _pic.Image = new Bitmap(src, w, h);
            }
            catch
            {
                // logo load aagalana blank ah irukkum
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _pic.Image?.Dispose();
        base.Dispose(disposing);
    }
}
