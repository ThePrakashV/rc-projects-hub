using System.Globalization;
using System.IO.Ports;
using System.Text;
using ClosedXML.Excel;

namespace RcGui;

/// <summary>
/// Project 3 : ESP-NOW receiver logger (dynamic array length).
/// RX ESP8266 USB serial la varra line:  "Sender 1 | Pkt #5 | Data: 15, 25, 35, ..."   (evolo values irundhalum OK)
/// Sender 1 -> tx1_log.xlsx , Sender 2 -> tx2_log.xlsx
/// Columns : Date | Time | Packet # | D1 | D2 | ... | Dn   (array length perusu aana Excel header-um thaanaave perusagum)
/// </summary>
public class EspNowLoggerPanel : UserControl
{
    private const int TX_COUNT = 2;
    private const int MAX_VALUES = 250;   // safety limit

    private record Row(DateTime Time, long Pkt, int[] D);

    private SerialPort _port;
    private readonly StringBuilder _buf = new();

    private readonly List<Row>[] _pending = { new List<Row>(), new List<Row>() };
    private readonly string[] _file =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "tx1_log.xlsx"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "tx2_log.xlsx")
    };

    private ComboBox _cbPort, _cbBaud;
    private Button _btnRefresh, _btnConnect, _btnDisconnect;
    private Label _lblConn;
    private readonly Label[] _lblFile = new Label[TX_COUNT];
    private readonly Label[] _lblSaved = new Label[TX_COUNT];
    private readonly Label[] _lblPkt = new Label[TX_COUNT];
    private readonly Label[] _lblTime = new Label[TX_COUNT];
    private readonly FlowLayoutPanel[] _wrap = new FlowLayoutPanel[TX_COUNT];
    private readonly List<Label>[] _cells = { new List<Label>(), new List<Label>() };
    private ListBox _log;
    private readonly System.Windows.Forms.Timer _retry = new() { Interval = 5000 };

    public EspNowLoggerPanel()
    {
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildTopBar(), 0, 0);
        root.Controls.Add(BuildCards(), 0, 1);
        root.Controls.Add(BuildLog(), 0, 2);
        Controls.Add(root);

        RefreshPorts();
        _cbBaud.SelectedItem = "115200";
        SetConnState(false);

        _retry.Tick += (s, e) => { for (int t = 0; t < TX_COUNT; t++) Flush(t); };
        _retry.Start();
    }

    // ───────────── UI ─────────────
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

        _lblConn = new Label { AutoSize = true, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 10), Margin = new Padding(10, 8, 0, 0) };
        bar.Controls.Add(_lblConn);
        return bar;
    }

    private Control BuildCards()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < TX_COUNT; i++)
            t.Controls.Add(BuildCard(i), i, 0);
        return t;
    }

    private Control BuildCard(int idx)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(6) };
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        // row 0 : title + Save as button
        var head = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 4) };
        var title = new Label
        {
            Text = $"TX{idx + 1}  (Sender {idx + 1})", Dock = DockStyle.Fill, ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 13, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft
        };
        var btnFile = Btn("Save as...", 100, Color.FromArgb(70, 90, 130));
        btnFile.Dock = DockStyle.Right;
        btnFile.Margin = new Padding(0);
        btnFile.Click += (s, e) => ChooseFile(idx);
        head.Controls.Add(title);     // Fill first,
        head.Controls.Add(btnFile);   // then Right edge
        t.Controls.Add(head, 0, 0);

        // row 1 : file path
        _lblFile[idx] = new Label
        {
            Text = "File: " + _file[idx], Dock = DockStyle.Fill, ForeColor = Theme.Dim, AutoEllipsis = true,
            Font = new Font("Segoe UI", 9.5f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0)
        };
        t.Controls.Add(_lblFile[idx], 0, 1);

        // row 2 : packet number + values count
        _lblPkt[idx] = new Label
        {
            Text = "Packet # : --", Dock = DockStyle.Fill, ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 12, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0)
        };
        t.Controls.Add(_lblPkt[idx], 0, 2);

        // row 3 : D1..Dn (dynamic, wrap + scroll)
        _wrap[idx] = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(4), BackColor = Theme.Panel
        };
        t.Controls.Add(_wrap[idx], 0, 3);

        // row 4 : updated time + saved status
        var foot = new Panel { Dock = DockStyle.Fill };
        _lblTime[idx] = new Label
        {
            Text = "no data yet", Dock = DockStyle.Left, Width = 170, ForeColor = Theme.Dim,
            Font = new Font("Segoe UI", 10), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0)
        };
        _lblSaved[idx] = new Label
        {
            Text = "", Dock = DockStyle.Fill, ForeColor = Theme.Dim, AutoEllipsis = true,
            Font = new Font("Segoe UI", 10), TextAlign = ContentAlignment.MiddleLeft
        };
        foot.Controls.Add(_lblSaved[idx]);   // Fill first,
        foot.Controls.Add(_lblTime[idx]);    // then Left edge
        t.Controls.Add(foot, 0, 4);

        card.Controls.Add(t);
        return card;
    }

    /// <summary>Array length maarina, D1..Dn cells ah thirumba build pannum.</summary>
    private void EnsureCells(int t, int n)
    {
        if (_cells[t].Count == n) return;

        var panel = _wrap[t];
        panel.SuspendLayout();
        foreach (Control c in panel.Controls.Cast<Control>().ToList())
        {
            panel.Controls.Remove(c);
            c.Dispose();
        }
        _cells[t].Clear();

        for (int k = 0; k < n; k++)
        {
            var cell = new Panel { Width = 92, Height = 64, BackColor = Theme.Card, Margin = new Padding(3) };
            var hdr = new Label
            {
                Text = "D" + (k + 1), Dock = DockStyle.Top, Height = 22, ForeColor = Theme.Dim,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter
            };
            var val = new Label
            {
                Text = "--", Dock = DockStyle.Fill, ForeColor = Theme.Green,
                Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter
            };
            cell.Controls.Add(val);   // Fill first,
            cell.Controls.Add(hdr);   // then Top edge
            panel.Controls.Add(cell);
            _cells[t].Add(val);
        }
        panel.ResumeLayout();
    }

    private Control BuildLog()
    {
        var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 4, 14, 10), BackColor = Theme.Bg };
        _log = new ListBox
        {
            Dock = DockStyle.Fill, BackColor = Theme.Panel, ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None, Font = new Font("Consolas", 10)
        };
        p.Controls.Add(_log);
        return p;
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

    private void AddLog(string msg)
    {
        _log.Items.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
        if (_log.Items.Count > 300) _log.Items.RemoveAt(0);
        _log.TopIndex = _log.Items.Count - 1;
    }

    private void ChooseFile(int t)
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Excel (*.xlsx)|*.xlsx", FileName = Path.GetFileName(_file[t]),
            InitialDirectory = Path.GetDirectoryName(_file[t]), OverwritePrompt = false
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        _file[t] = dlg.FileName;
        _lblFile[t].Text = "File: " + _file[t];
    }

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
            _port = new SerialPort(name, baud, Parity.None, 8, StopBits.One) { DtrEnable = false, RtsEnable = false, ReadTimeout = 500 };
            _port.DataReceived += Port_DataReceived;
            _port.Open();
            _buf.Clear();
            SetConnState(true);
            AddLog($"Connected {name} @ {baud}");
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
        AddLog("Disconnected");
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
        if (_buf.Length > 8000) _buf.Clear();
    }

    /// <summary>"Sender 1 | Pkt #5 | Data: 15, 25, 35, ..."  (any number of values)</summary>
    private void ParseLine(string line)
    {
        line = line.Trim();
        if (!line.StartsWith("Sender ")) return;

        string[] parts = line.Split('|');
        if (parts.Length != 3) return;

        if (!int.TryParse(parts[0].Replace("Sender", "").Trim(), out int id)) return;
        if (id < 1 || id > TX_COUNT)
        {
            AddLog($"Sender {id} - ignore (TX1/TX2 mattum)");
            return;
        }

        string pk = parts[1].Replace("Pkt", "").Replace("#", "").Trim();
        if (!long.TryParse(pk, out long pkt)) return;

        int colon = parts[2].IndexOf(':');
        if (colon < 0) return;
        string[] vals = parts[2].Substring(colon + 1)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (vals.Length == 0 || vals.Length > MAX_VALUES) return;

        var d = new int[vals.Length];
        for (int k = 0; k < vals.Length; k++)
            if (!int.TryParse(vals[k], NumberStyles.Integer, CultureInfo.InvariantCulture, out d[k])) return;

        int t = id - 1;
        var now = DateTime.Now;
        EnsureCells(t, d.Length);
        _lblPkt[t].Text = $"Packet # : {pkt}   |   Values : {d.Length}";
        _lblTime[t].Text = "updated " + now.ToString("HH:mm:ss");
        for (int k = 0; k < d.Length; k++) _cells[t][k].Text = d[k].ToString(CultureInfo.InvariantCulture);
        AddLog($"TX{id} | Pkt #{pkt} | {string.Join(", ", d)}");

        _pending[t].Add(new Row(now, pkt, d));
        Flush(t);
    }

    // ───────────── Excel ─────────────
    private void Flush(int t)
    {
        if (_pending[t].Count == 0) return;
        try
        {
            using var wb = File.Exists(_file[t]) ? new XLWorkbook(_file[t]) : new XLWorkbook();
            var ws = wb.Worksheets.FirstOrDefault() ?? wb.Worksheets.Add("Log");

            // header : Date | Time | Packet # | D1..Dn
            int existing = 0;   // ippo header la ethanai D columns irukku
            if (ws.LastRowUsed() == null)
            {
                ws.Cell(1, 1).Value = "Date";
                ws.Cell(1, 2).Value = "Time";
                ws.Cell(1, 3).Value = "Packet #";
                ws.Row(1).Style.Font.Bold = true;
                ws.Column(1).Width = 12;
                ws.Column(2).Width = 10;
                ws.Column(3).Width = 10;
            }
            else
            {
                existing = Math.Max(0, (ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 3) - 3);
            }

            // array length perusu aana pudhu D headers add
            int maxN = _pending[t].Max(p => p.D.Length);
            for (int k = existing; k < maxN; k++)
            {
                ws.Cell(1, 4 + k).Value = "D" + (k + 1);
                ws.Cell(1, 4 + k).Style.Font.Bold = true;
                ws.Column(4 + k).Width = 8;
            }

            int r = (ws.LastRowUsed()?.RowNumber() ?? 1) + 1;
            foreach (var p in _pending[t])
            {
                ws.Cell(r, 1).Value = p.Time.Date;
                ws.Cell(r, 1).Style.DateFormat.Format = "yyyy-mm-dd";
                ws.Cell(r, 2).Value = p.Time.TimeOfDay;
                ws.Cell(r, 2).Style.DateFormat.Format = "hh:mm:ss";
                ws.Cell(r, 3).Value = p.Pkt;
                for (int k = 0; k < p.D.Length; k++) ws.Cell(r, 4 + k).Value = p.D[k];
                r++;
            }
            wb.SaveAs(_file[t]);
            _pending[t].Clear();
            _lblSaved[t].Text = "Saved " + DateTime.Now.ToString("HH:mm:ss");
            _lblSaved[t].ForeColor = Theme.Green;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _lblSaved[t].Text = $"Excel open la irukku - close pannunga. {_pending[t].Count} row(s) waiting...";
            _lblSaved[t].ForeColor = Theme.Red;
        }
        catch (Exception ex)
        {
            _lblSaved[t].Text = "Write error: " + ex.Message;
            _lblSaved[t].ForeColor = Theme.Red;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _retry.Dispose();
            ClosePort();
            for (int t = 0; t < TX_COUNT; t++) Flush(t);
        }
        base.Dispose(disposing);
    }
}
