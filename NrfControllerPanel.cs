using System.IO.Ports;
using System.Text;

namespace RcGui;

/// <summary>
/// Project 2 : NRF24 RC transmitter dashboard.
/// TX Arduino Serial.println output ah parse panni GUI animate pannum.
///
///  data[0..3]  = Button1..4   (INPUT_PULLUP: 0 = pressed)
///  data[4..5]  = Toggle1..2   (INPUT_PULLUP: 0 = ON)
///  data[6..7]  = Left  joystick X,Y   (A0, A1)  0-1023
///  data[8..9]  = Right joystick X,Y   (A2, A3)  0-1023
///  data[10]    = Right pot (A6) 0-1023
///  data[11]    = Left  pot (A7) 0-1023
///  data[12]    = Roll  (angleX)
///  data[13]    = Pitch (angleY)
/// </summary>
public class NrfControllerPanel : UserControl
{
    private const int TOTAL = 14;
    /// <summary>INPUT_PULLUP so press/ON = 0. Un wiring ku opposite na false pannunga.</summary>
    private const bool ACTIVE_LOW = true;

    private readonly int[] _d = new int[TOTAL];
    private SerialPort _port;
    private readonly StringBuilder _buf = new();
    private DateTime _lastRx = DateTime.MinValue;
    private bool _nrfOk;

    // top bar
    private ComboBox _cbPort, _cbBaud;
    private Button _btnRefresh, _btnConnect, _btnDisconnect;
    private StatusLed _led;
    private Label _lblNrf, _lblConn;

    // widgets
    private JoystickControl _jsL, _jsR;
    private GaugeControl _gL, _gR;
    private AttitudeIndicator _att;
    private ToggleSwitch _tg1, _tg2;
    private readonly OnOffButton[] _btn = new OnOffButton[4];
    private readonly System.Windows.Forms.Timer _watchdog = new() { Interval = 300 };

    public NrfControllerPanel()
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
        SetNrf(false, "NRF: Not connected");

        _watchdog.Tick += (s, e) =>
        {
            // serial open irukku aana 1.5 sec ah data varalana -> red
            if (_port is { IsOpen: true } && (DateTime.Now - _lastRx).TotalMilliseconds > 1500 && _nrfOk)
                SetNrf(false, "NRF: No data from TX");
        };
        _watchdog.Start();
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

        _lblConn = new Label { AutoSize = true, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 10), Margin = new Padding(14, 8, 24, 0) };
        bar.Controls.Add(_lblConn);

        _led = new StatusLed { Margin = new Padding(0, 0, 4, 0) };
        bar.Controls.Add(_led);
        _lblNrf = new Label { AutoSize = true, ForeColor = Theme.Text, Font = new Font("Segoe UI", 11, FontStyle.Bold), Margin = new Padding(0, 7, 0, 0) };
        bar.Controls.Add(_lblNrf);

        return bar;
    }

    private Control BuildBody()
    {
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(8) };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));

        // left column
        _jsL = new JoystickControl { Title = "LEFT JOYSTICK (A0 / A1)", Dock = DockStyle.Fill, Margin = new Padding(4) };
        _gL = new GaugeControl { Title = "LEFT POT (A7)", Dock = DockStyle.Fill, Margin = new Padding(4) };
        body.Controls.Add(TwoRows(_jsL, _gL), 0, 0);

        // centre column
        var centre = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        centre.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        centre.RowStyles.Add(new RowStyle(SizeType.Percent, 18));
        centre.RowStyles.Add(new RowStyle(SizeType.Percent, 26));

        _att = new AttitudeIndicator { Dock = DockStyle.Fill, Margin = new Padding(4) };
        centre.Controls.Add(_att, 0, 0);

        var tgRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        tgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _tg1 = new ToggleSwitch { Title = "Toggle 1 (D4)", Dock = DockStyle.Fill, Margin = new Padding(4) };
        _tg2 = new ToggleSwitch { Title = "Toggle 2 (D7)", Dock = DockStyle.Fill, Margin = new Padding(4) };
        tgRow.Controls.Add(_tg1, 0, 0);
        tgRow.Controls.Add(_tg2, 1, 0);
        centre.Controls.Add(tgRow, 0, 1);

        var btRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
        string[] names = { "Button 1 (D2)", "Button 2 (D3)", "Button 3 (D8)", "Button 4 (D9)" };
        for (int i = 0; i < 4; i++)
        {
            btRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            _btn[i] = new OnOffButton { Title = names[i], Dock = DockStyle.Fill, Margin = new Padding(4) };
            btRow.Controls.Add(_btn[i], i, 0);
        }
        centre.Controls.Add(btRow, 0, 2);
        body.Controls.Add(centre, 1, 0);

        // right column
        _jsR = new JoystickControl { Title = "RIGHT JOYSTICK (A2 / A3)", Dock = DockStyle.Fill, Margin = new Padding(4) };
        _gR = new GaugeControl { Title = "RIGHT POT (A6)", Dock = DockStyle.Fill, Margin = new Padding(4) };
        body.Controls.Add(TwoRows(_jsR, _gR), 2, 0);

        return body;
    }

    private static TableLayoutPanel TwoRows(Control a, Control b)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        t.Controls.Add(a, 0, 0);
        t.Controls.Add(b, 0, 1);
        return t;
    }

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
            int baud = int.Parse((string)_cbBaud.SelectedItem);
            _port = new SerialPort(name, baud, Parity.None, 8, StopBits.One) { DtrEnable = true, ReadTimeout = 500 };
            _port.DataReceived += Port_DataReceived;
            _port.Open();
            _buf.Clear();
            _lastRx = DateTime.Now;
            SetConnState(true);
            SetNrf(false, "NRF: Waiting for data...");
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
        SetNrf(false, "NRF: Not connected");
        ResetWidgets();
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
        _lblConn.Text = connected ? $"● Serial connected ({_cbPort.SelectedItem} @ {_cbBaud.SelectedItem})" : "● Serial disconnected";
        _lblConn.ForeColor = connected ? Theme.Green : Theme.Dim;
    }

    private void SetNrf(bool ok, string text)
    {
        _nrfOk = ok;
        _led.On = ok;
        _lblNrf.Text = text;
        _lblNrf.ForeColor = ok ? Theme.Green : Theme.Red;
    }

    private void Port_DataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            string s = _port.ReadExisting();
            if (s.Length == 0 || IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(() => Feed(s)));
        }
        catch { /* port closing */ }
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

    private void ParseLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0) return;
        _lastRx = DateTime.Now;

        if (line.StartsWith("data["))
        {
            int close = line.IndexOf(']');
            int eq = line.IndexOf('=');
            if (close > 5 && eq > close &&
                int.TryParse(line.Substring(5, close - 5), out int idx) &&
                int.TryParse(line.Substring(eq + 1).Trim(), out int val))
            {
                if (idx >= 0 && idx < TOTAL) _d[idx] = val;
                if (idx == TOTAL - 1) ApplyData();   // last value vandha UI update
            }
        }
        else if (line.StartsWith("All data sent"))
        {
            SetNrf(true, "NRF: Connected");
        }
        else if (line.StartsWith("Send failed"))
        {
            SetNrf(false, "NRF: Not connected (send failed)");
        }
        else if (line.Contains("not detected"))
        {
            SetNrf(false, "NRF24L01 module not detected!");
        }
    }

    private void ApplyData()
    {
        _btn[0].On = Active(_d[0]);
        _btn[1].On = Active(_d[1]);
        _btn[2].On = Active(_d[2]);
        _btn[3].On = Active(_d[3]);
        _tg1.Checked = Active(_d[4]);
        _tg2.Checked = Active(_d[5]);

        _jsL.SetValue(_d[6], _d[7]);
        _jsR.SetValue(_d[8], _d[9]);
        _gR.SetRaw(_d[10]);
        _gL.SetRaw(_d[11]);
        _att.SetAngles(_d[12], _d[13]);
    }

    private static bool Active(int v) => ACTIVE_LOW ? v == 0 : v != 0;

    private void ResetWidgets()
    {
        Array.Clear(_d, 0, _d.Length);
        _d[6] = _d[7] = _d[8] = _d[9] = 512;
        ApplyData();
        foreach (var b in _btn) b.On = false;
        _tg1.Checked = _tg2.Checked = false;
        _gL.SetRaw(0); _gR.SetRaw(0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _watchdog.Dispose();
            ClosePort();
        }
        base.Dispose(disposing);
    }
}
