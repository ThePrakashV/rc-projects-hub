using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;

namespace RcGui;

/// <summary>
/// Project 4 : Water quality sensors dashboard (Salinity, Dissolved Oxygen, Ammonia, Temperature, pH).
///
/// Serial line format (any order, separator , | ;  and  : or = ):
///   Salinity: 28.5, DO: 7.42, NH3: 0.25, Temp: 28.4, pH: 7.6
/// Keys: sal/salinity | do/oxygen | nh3/ammonia | temp/temperature | ph
/// Hardware illaama test panna "Demo" button click pannunga.
/// </summary>
public class WaterQualityPanel : UserControl
{
    private static readonly Regex Num = new(@"^\s*[-+]?\d+(\.\d+)?", RegexOptions.Compiled);

    private SerialPort _port;
    private readonly StringBuilder _buf = new();
    private readonly Random _rnd = new();
    private double _dSal = 28.5, _dDo = 7.4, _dNh3 = 0.25, _dTemp = 28.4, _dPh = 7.6;

    // top bar
    private ComboBox _cbPort, _cbBaud;
    private Button _btnRefresh, _btnConnect, _btnDisconnect, _btnDemo;
    private Label _lblConn, _lblRx;

    // gauges
    private SensorGauge _gSal, _gDo, _gNh3, _gTemp;
    private PhGauge _gPh;

    private readonly System.Windows.Forms.Timer _demo = new() { Interval = 1000 };

    public WaterQualityPanel()
    {
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildTopBar(), 0, 0);
        root.Controls.Add(BuildBody(), 0, 1);
        Controls.Add(root);

        RefreshPorts();
        _cbBaud.SelectedItem = "9600";
        SetConnState(false);

        _demo.Tick += (s, e) => DemoTick();
    }

    // ───────────── UI building ─────────────
    private Control BuildTopBar()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Panel,
            Padding = new Padding(12, 10, 0, 0), WrapContents = false
        };

        bar.Controls.Add(Lbl("Port:"));
        _cbPort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Font = new Font("Segoe UI", 10.5f), Margin = new Padding(0, 3, 6, 0) };
        _cbPort.DropDown += (s, e) => RefreshPorts();
        bar.Controls.Add(_cbPort);

        _btnRefresh = Btn("⟳", 36, Color.FromArgb(70, 90, 130));
        _btnRefresh.Click += (s, e) => RefreshPorts();
        bar.Controls.Add(_btnRefresh);

        bar.Controls.Add(Lbl("Baudrate:"));
        _cbBaud = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 95, Font = new Font("Segoe UI", 10.5f), Margin = new Padding(0, 3, 12, 0) };
        _cbBaud.Items.AddRange(new object[] { "9600", "19200", "38400", "57600", "115200" });
        bar.Controls.Add(_cbBaud);

        _btnConnect = Btn("Connect", 100, Color.FromArgb(0, 150, 80));
        _btnConnect.Click += (s, e) => Connect();
        bar.Controls.Add(_btnConnect);

        _btnDisconnect = Btn("Disconnect", 110, Color.FromArgb(190, 50, 50));
        _btnDisconnect.Click += (s, e) => Disconnect();
        bar.Controls.Add(_btnDisconnect);

        _btnDemo = Btn("Demo: OFF", 110, Color.FromArgb(70, 90, 130));
        _btnDemo.Click += (s, e) => ToggleDemo();
        bar.Controls.Add(_btnDemo);

        _lblConn = new Label { AutoSize = true, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 10), Margin = new Padding(10, 8, 20, 0) };
        bar.Controls.Add(_lblConn);

        _lblRx = new Label { AutoSize = true, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 10), Margin = new Padding(0, 8, 0, 0), Text = "no data yet" };
        bar.Controls.Add(_lblRx);

        return bar;
    }

    private Control BuildBody()
    {
        // layout:  row 0 = Salinity | DO | Ammonia      row 1 = Temperature | pH (2 columns wide)
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Padding = new Padding(8) };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        // Salinity 0-35 PSU
        _gSal = MakeGauge("SALINITY METER", "PSU", 0, 35, 1, 7);
        _gSal.Zones.Add(new Zone(0, 10, Color.FromArgb(30, 144, 255), "Low"));
        _gSal.Zones.Add(new Zone(10, 20, Color.FromArgb(0, 200, 90), "Good"));
        _gSal.Zones.Add(new Zone(20, 28, Color.FromArgb(255, 170, 0), "High"));
        _gSal.Zones.Add(new Zone(28, 35, Color.FromArgb(235, 40, 40), "Very High"));

        // Dissolved Oxygen 0-10 mg/L (low = bad)
        _gDo = MakeGauge("DISSOLVED OXYGEN (DO)", "mg/L", 0, 10, 2, 5);
        _gDo.Zones.Add(new Zone(0, 3, Color.FromArgb(235, 40, 40), "Critical"));
        _gDo.Zones.Add(new Zone(3, 5, Color.FromArgb(255, 150, 0), "Low"));
        _gDo.Zones.Add(new Zone(5, 8, Color.FromArgb(0, 200, 90), "Good"));
        _gDo.Zones.Add(new Zone(8, 10, Color.FromArgb(30, 144, 255), "High"));

        // Ammonia 0-2 mg/L
        _gNh3 = MakeGauge("AMMONIA METER (NH3)", "mg/L", 0, 2, 2, 4);
        _gNh3.Zones.Add(new Zone(0, 0.5, Color.FromArgb(0, 200, 90), "Safe"));
        _gNh3.Zones.Add(new Zone(0.5, 1.0, Color.FromArgb(255, 220, 0), "Warning"));
        _gNh3.Zones.Add(new Zone(1.0, 1.5, Color.FromArgb(255, 150, 0), "High"));
        _gNh3.Zones.Add(new Zone(1.5, 2.0, Color.FromArgb(235, 40, 40), "Danger"));

        // Temperature 0-50 C
        _gTemp = MakeGauge("TEMPERATURE", "°C", 0, 50, 1, 5);
        _gTemp.Zones.Add(new Zone(0, 20, Color.FromArgb(30, 144, 255), "Cold"));
        _gTemp.Zones.Add(new Zone(20, 24, Color.FromArgb(255, 220, 0), "Cool"));
        _gTemp.Zones.Add(new Zone(24, 32, Color.FromArgb(0, 200, 90), "Good"));
        _gTemp.Zones.Add(new Zone(32, 36, Color.FromArgb(255, 150, 0), "Hot"));
        _gTemp.Zones.Add(new Zone(36, 50, Color.FromArgb(235, 40, 40), "Danger"));

        // pH 0-14
        _gPh = new PhGauge { Title = "pH METER", Dock = DockStyle.Fill, Margin = new Padding(4) };

        body.Controls.Add(_gSal, 0, 0);
        body.Controls.Add(_gDo, 1, 0);
        body.Controls.Add(_gNh3, 2, 0);
        body.Controls.Add(_gTemp, 0, 1);
        body.Controls.Add(_gPh, 1, 1);
        body.SetColumnSpan(_gPh, 2);
        return body;
    }

    private static SensorGauge MakeGauge(string title, string unit, double min, double max, int decimals, int ticks) => new()
    {
        Title = title, Unit = unit, Min = min, Max = max, Decimals = decimals, TickSegments = ticks,
        Dock = DockStyle.Fill, Margin = new Padding(4)
    };

    private static Label Lbl(string t) => new()
    {
        Text = t, AutoSize = true, ForeColor = Theme.Text,
        Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 6, 6, 0)
    };

    private static Button Btn(string t, int w, Color c) => new()
    {
        Text = t, Width = w, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = c, ForeColor = Color.White,
        Font = new Font("Segoe UI", 10, FontStyle.Bold), Margin = new Padding(0, 1, 8, 0), Cursor = Cursors.Hand,
        FlatAppearance = { BorderSize = 0 }
    };

    // ───────────── serial ─────────────
    private void RefreshPorts()
    {
        string cur = _cbPort.SelectedItem as string;
        var ports = SerialPort.GetPortNames().OrderBy(p => p.Length).ThenBy(p => p).ToArray();
        _cbPort.Items.Clear();
        _cbPort.Items.AddRange(ports);
        if (cur != null && ports.Contains(cur)) _cbPort.SelectedItem = cur;
        else if (ports.Length > 0) _cbPort.SelectedIndex = 0;
    }

    private void Connect()
    {
        if (_port is { IsOpen: true }) return;
        if (_cbPort.SelectedItem is not string name)
        {
            MessageBox.Show("COM port select pannunga.", "Port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            StopDemo();
            int baud = int.Parse((string)_cbBaud.SelectedItem);
            _port = new SerialPort(name, baud, Parity.None, 8, StopBits.One) { DtrEnable = false, RtsEnable = false, ReadTimeout = 500 };
            _port.DataReceived += Port_DataReceived;
            _port.Open();
            _buf.Clear();
            SetConnState(true);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Connect aagala:\n" + ex.Message, "Serial error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            ClosePort();
            SetConnState(false);
        }
    }

    private void Disconnect()
    {
        ClosePort();
        SetConnState(false);
        ClearGauges();
    }

    private void ClosePort()
    {
        if (_port == null) return;
        try
        {
            _port.DataReceived -= Port_DataReceived;
            if (_port.IsOpen) _port.Close();
        }
        catch { }
        _port.Dispose();
        _port = null;
    }

    private void SetConnState(bool connected)
    {
        _btnConnect.Enabled = !connected;
        _btnDisconnect.Enabled = connected;
        _cbPort.Enabled = !connected;
        _cbBaud.Enabled = !connected;
        _btnRefresh.Enabled = !connected;
        _lblConn.Text = connected ? $"● Connected ({_cbPort.SelectedItem} @ {_cbBaud.SelectedItem})" : "● Disconnected";
        _lblConn.ForeColor = connected ? Theme.Green : Theme.Dim;
    }

    private void Port_DataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            string s = _port.ReadExisting();
            if (s.Length == 0 || IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(() => Feed(s)));
        }
        catch { /* port closing / USB unplugged */ }
    }

    // ───────────── parsing ─────────────
    private void Feed(string chunk)
    {
        _buf.Append(chunk);
        string all = _buf.ToString();
        int nl;
        while ((nl = all.IndexOf('\n')) >= 0)
        {
            ParseLine(all.Substring(0, nl));
            all = all.Substring(nl + 1);
        }
        _buf.Clear();
        _buf.Append(all);
        if (_buf.Length > 4000) _buf.Clear();   // safety
    }

    /// <summary>"Salinity: 28.5, DO: 7.42, NH3: 0.25, Temp: 28.4, pH: 7.6"</summary>
    private void ParseLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0) return;

        bool any = false;
        foreach (string tok in line.Split(new[] { ',', '|', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int sep = tok.IndexOfAny(new[] { ':', '=' });
            if (sep <= 0) continue;

            string key = tok.Substring(0, sep).Trim().ToLowerInvariant();
            var m = Num.Match(tok.Substring(sep + 1));
            if (!m.Success) continue;
            if (!double.TryParse(m.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) continue;

            if (Apply(key, v)) any = true;
        }

        if (any)
        {
            _lblRx.Text = "last data " + DateTime.Now.ToString("HH:mm:ss");
            _lblRx.ForeColor = Theme.Green;
        }
    }

    private bool Apply(string key, double v)
    {
        if (key.Contains("sal")) { _gSal.SetValue(v); return true; }
        if (key == "do" || key.Contains("oxy")) { _gDo.SetValue(v); return true; }
        if (key.Contains("nh3") || key.Contains("amm")) { _gNh3.SetValue(v); return true; }
        if (key.Contains("temp")) { _gTemp.SetValue(v); return true; }
        if (key == "ph" || key.StartsWith("ph ")) { _gPh.SetValue(v); return true; }
        return false;
    }

    private void ClearGauges()
    {
        _gSal.Clear(); _gDo.Clear(); _gNh3.Clear(); _gTemp.Clear(); _gPh.Clear();
        _lblRx.Text = "no data yet";
        _lblRx.ForeColor = Theme.Dim;
    }

    // ───────────── demo mode ─────────────
    private void ToggleDemo()
    {
        if (_demo.Enabled) { StopDemo(); ClearGauges(); return; }
        if (_port is { IsOpen: true })
        {
            MessageBox.Show("Serial connected irukku. Munnadi Disconnect pannunga.", "Demo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _demo.Start();
        _btnDemo.Text = "Demo: ON";
        _btnDemo.BackColor = Color.FromArgb(0, 150, 80);
        DemoTick();
    }

    private void StopDemo()
    {
        _demo.Stop();
        _btnDemo.Text = "Demo: OFF";
        _btnDemo.BackColor = Color.FromArgb(70, 90, 130);
    }

    private static double Walk(Random r, double cur, double step, double lo, double hi)
        => Math.Max(lo, Math.Min(hi, cur + (r.NextDouble() - 0.5) * step));

    private void DemoTick()
    {
        _dSal = Walk(_rnd, _dSal, 1.5, 0, 35);
        _dDo = Walk(_rnd, _dDo, 0.8, 0, 10);
        _dNh3 = Walk(_rnd, _dNh3, 0.2, 0, 2);
        _dTemp = Walk(_rnd, _dTemp, 1.0, 0, 50);
        _dPh = Walk(_rnd, _dPh, 0.6, 0, 14);

        _gSal.SetValue(_dSal);
        _gDo.SetValue(_dDo);
        _gNh3.SetValue(_dNh3);
        _gTemp.SetValue(_dTemp);
        _gPh.SetValue(_dPh);

        _lblRx.Text = "demo data " + DateTime.Now.ToString("HH:mm:ss");
        _lblRx.ForeColor = Theme.Cyan;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _demo.Dispose();
            ClosePort();
        }
        base.Dispose(disposing);
    }
}
