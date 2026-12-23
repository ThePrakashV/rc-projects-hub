namespace RcGui;

/// <summary>
/// Main file: dropdown illa. Company name kku keela Home / Previous / Next buttons mattum.
/// Pudhu project add panna "_pages" list la oru line add pannunga (Home eppavum first).
/// </summary>
public class MainForm : Form
{
    private record PageItem(string Name, Func<Control> Create);

    private readonly List<PageItem> _pages = new()
    {
        new PageItem("Home", () => new HomePanel()),
        new PageItem("Project 2 - NRF24 RC Transmitter Dashboard", () => new NrfControllerPanel()),
        new PageItem("Project 3 - ESP-NOW Logger", () => new EspNowLoggerPanel()),
        new PageItem("Project 4 - Water Quality Sensors", () => new WaterQualityPanel()),
        // new PageItem("Project 5 - Something else", () => new MyOtherPanel()),
    };

    private readonly Panel _host = new();
    private readonly TableLayoutPanel _bar = new();
    private readonly Button _btnHome, _btnPrev, _btnNext;
    private Control _current;
    private int _index = -1;

    public MainForm()
    {
        Text = "RC Projects Hub";
        Size = new Size(1300, 820);
        MinimumSize = new Size(1000, 700);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;

        _host.Dock = DockStyle.Fill;
        _host.BackColor = Theme.Bg;

        _btnHome = MakeButton("Home", Color.FromArgb(0, 150, 80));
        _btnPrev = MakeButton("Previous", Color.FromArgb(70, 90, 130));
        _btnNext = MakeButton("Next", Color.FromArgb(70, 90, 130));
        _btnHome.Click += (s, e) => ShowPage(0);
        _btnPrev.Click += (s, e) => ShowPage(_index - 1);
        _btnNext.Click += (s, e) => ShowPage(_index + 1);

        // bottom bar (company name kku keela) - blue strip illa, page background dhaan
        _bar.Dock = DockStyle.Bottom;
        _bar.Height = 58;
        _bar.RowCount = 1;
        _bar.ColumnCount = 5;
        _bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        _bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        _bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        _bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _bar.Controls.Add(_btnHome, 1, 0);
        _bar.Controls.Add(_btnPrev, 2, 0);
        _bar.Controls.Add(_btnNext, 3, 0);

        Controls.Add(_host);   // Fill first,
        Controls.Add(_bar);    // then Bottom edge

        ShowPage(0);           // app open aana home page (logo)
    }

    private static Button MakeButton(string text, Color color) => new()
    {
        Text = text,
        Width = 92,
        Height = 38,
        FlatStyle = FlatStyle.Flat,
        BackColor = color,
        ForeColor = Color.White,
        Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
        Cursor = Cursors.Hand,
        Anchor = AnchorStyles.None,
        FlatAppearance = { BorderSize = 0 }
    };

    private void ShowPage(int index)
    {
        if (index < 0 || index >= _pages.Count || index == _index) return;

        if (_current != null)
        {
            _host.Controls.Remove(_current);
            _current.Dispose();   // serial port close aagum
        }

        _index = index;
        _current = _pages[index].Create();
        _current.Dock = DockStyle.Fill;
        _host.Controls.Add(_current);

        _bar.BackColor = index == 0 ? Color.White : Theme.Bg;   // home = white, project = dark
        Text = index == 0 ? "RC Projects Hub" : "RC Projects Hub - " + _pages[index].Name;
        _btnHome.Enabled = _index != 0;
        _btnPrev.Enabled = _index > 0;
        _btnNext.Enabled = _index < _pages.Count - 1;
    }
}
