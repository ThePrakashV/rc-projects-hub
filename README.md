# RC Projects Hub

A Windows Forms (.NET 8) desktop app that brings several Arduino / ESP8266 serial dashboards into one window.

Developed for **PRO-VIRTUAL TECHNOLOGY AUTOMATIONS PRIVATE LIMITED**.

## Features

The app opens on a Home page with the company logo. Use **Home**, **Previous** and **Next** to move between pages.

| Page | What it does | Default baud |
|------|--------------|--------------|
| Project 2: NRF24 RC Transmitter Dashboard | Animated joysticks, potentiometer gauges, toggles, buttons and roll/pitch horizon | 9600 |
| Project 3: ESP-NOW Logger | Shows data from two ESP-NOW senders and logs it to Excel | 115200 |
| Project 4: Water Quality Sensors | Gauges for salinity, dissolved oxygen, ammonia, temperature and pH, with a demo mode | 9600 |

Leaving a project page closes its serial port, so ESP-NOW logging runs only while that page is open.

## Requirements

- Windows 10 or 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- A board connected over USB serial (not needed for the water quality demo mode)

NuGet packages (restored automatically):

| Package | Version | Used for |
|---------|---------|----------|
| ClosedXML | 0.104.2 | Writing `.xlsx` logs |
| System.IO.Ports | 8.0.0 | Serial communication |

## Getting Started

```cmd
git clone https://github.com/ThePrakashV/rc-projects-hub.git
cd rc-projects-hub
dotnet restore
dotnet run
```

Keep `logo_pro_vt.png` in the project root. It is copied to the output folder at build time.

On any project page: select the COM port, check the baud rate and click **Connect**. Close the Arduino Serial Monitor first, because only one program can use a port at a time.

## Serial Data Formats

Each line must end with a newline. The Arduino / ESP8266 sketches are not part of this repository.

### Project 2: NRF24 RC Transmitter

The transmitter prints one value per line. The screen updates when `data[13]` arrives.

```
data[0] = 1
data[1] = 1
...
data[13] = 0
All data sent
```

| Index | Signal | Pin | Range |
|-------|--------|-----|-------|
| 0 to 3 | Buttons 1 to 4 | D2, D3, D8, D9 | 0 = pressed |
| 4, 5 | Toggles 1, 2 | D4, D7 | 0 = ON |
| 6, 7 | Left joystick X, Y | A0, A1 | 0 to 1023 |
| 8, 9 | Right joystick X, Y | A2, A3 | 0 to 1023 |
| 10 | Right potentiometer | A6 | 0 to 1023 |
| 11 | Left potentiometer | A7 | 0 to 1023 |
| 12 | Roll | | degrees |
| 13 | Pitch | | degrees |

Status lines: `All data sent` marks the link as connected. `Send failed`, or any line containing `not detected`, marks it as not connected. No data for 1.5 seconds also turns the indicator red.

If your wiring is active-high, set `ACTIVE_LOW = false` in `NrfControllerPanel.cs`.

### Project 3: ESP-NOW Logger

```
Sender 1 | Pkt #5 | Data: 15, 25, 35
```

- Sender IDs `1` and `2` are accepted.
- Each packet can carry 1 to 250 integer values. New columns are added as needed.
- Logs are saved to `Documents\tx1_log.xlsx` and `Documents\tx2_log.xlsx`. Use **Save as...** to choose another file.
- Columns: `Date | Time | Packet # | D1 ... Dn`
- If the Excel file is open, rows wait in memory and are retried every 5 seconds. Close Excel before leaving the page or exiting the app, or the waiting rows are lost.

### Project 4: Water Quality Sensors

```
Salinity: 28.5, DO: 7.42, NH3: 0.25, Temp: 28.4, pH: 7.6
```

Keys can be in any order, separated by `,` `|` or `;`, with `:` or `=` before the value.

| Sensor | Keys | Gauge range |
|--------|------|-------------|
| Salinity | `sal`, `salinity` | 0 to 35 PSU |
| Dissolved oxygen | `do`, `oxygen` | 0 to 10 mg/L |
| Ammonia | `nh3`, `ammonia` | 0 to 2 mg/L |
| Temperature | `temp`, `temperature` | 0 to 50 °C |
| pH | `ph` | 0 to 14 |

Click **Demo** to try the gauges without hardware.

## Project Structure

```
├── Program.cs              # Entry point
├── MainForm.cs             # Main window and page navigation
├── HomePanel.cs            # Logo home page
├── NrfControllerPanel.cs   # Project 2
├── EspNowLoggerPanel.cs    # Project 3
├── WaterQualityPanel.cs    # Project 4
├── Controls.cs             # Theme and custom controls
├── SensorGauge.cs          # Reusable sensor gauge
├── PhGauge.cs              # pH scale gauge
├── RcGui.csproj
└── logo_pro_vt.png
```

## Adding a New Page

1. Create a `UserControl` for the project.
2. Add one line to the `_pages` list in `MainForm.cs`:

```csharp
new PageItem("Project 5 - My Project", () => new MyProjectPanel()),
```

## Publishing an EXE

```cmd
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

Copy the whole `publish` folder to the target PC.
"# rc-projects-hub" 
