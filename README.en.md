<p align="center"><img src="Storyboard/assets/daybox-mark.svg" width="76" alt="DayBox logo"></p>
<h1 align="center">DayBox</h1>
<p align="center"><a href="README.md">한국어</a> · <strong>English</strong></p>
<p align="center"><strong>Your schedule, widgets, and shortcuts on your Windows desktop.</strong></p>

<p align="center">
  <a href="#quick-start"><img src="https://img.shields.io/badge/Windows%2011-x64-8d76ed?style=flat-square&amp;logo=windows11&amp;logoColor=white" alt="Windows 11 x64"></a>
  <a href="#run-from-source"><img src="https://img.shields.io/badge/.NET%2010-WPF-6b52b4?style=flat-square&amp;logo=dotnet&amp;logoColor=white" alt=".NET 10 and WPF"></a>
  <a href="https://github.com/ghminx/DayBox/releases"><img src="https://img.shields.io/badge/GitHub%20Releases-Portable%20ZIP-87d1bb?style=flat-square&amp;logo=github&amp;logoColor=white" alt="Portable ZIP on GitHub Releases"></a>
</p>

![DayBox Home storyboard with today's schedule, weather, AI Usage, and PC Status widgets](docs/showcase/daybox-cover.png)

**DayBox** is a personal dashboard for your Windows desktop. Use Home to see your schedule and PC status, Calendar to manage events, and Deck to launch the tools you use. DayBox stores your schedule and layout settings on your PC.

[Quick start](#quick-start) · [Tabs and features](#tabs-and-features) · [Widgets and integrations](#widgets-and-integrations) · [Data management](#data-management) · [Storyboard (Korean)](Storyboard/README.md)

## Quick start

1. On Windows 11 x64, download `DayBox-<version>-win-x64.zip` from [GitHub Releases](https://github.com/ghminx/DayBox/releases).
2. Extract the entire ZIP to a folder and run `DayBox.exe`. The ZIP includes the .NET Desktop Runtime, so you can run DayBox without an installer or a separate .NET installation.
3. Right-click the **DayBox** icon in the taskbar notification area to show or hide the panel, move and resize it, or exit.

- **Add an event** by clicking a date in Calendar and selecting **일정 추가** (Add event). Events can be all-day or timed and can use a D-Day countdown, a reminder, or monthly recurrence.
- Monthly events fall on the last day when the selected date is unavailable. An event set for the 31st occurs on February 28 or 29 and on April 30.
- **Add a widget** from **위젯 추가** (Add widgets) on Home. Drag an edge or corner of its card to resize it.
- **Create a shortcut** from **Deck → Deck 설정 → 버튼 추가** (Deck settings → Add button). Choose an app, file, folder, or web address.
- SmartScreen may warn when you first run an unsigned preview build. Smart App Control or your organization's security policy may block execution. [SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) · [Smart App Control](https://support.microsoft.com/en-gb/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)
- To verify the ZIP, compare the official release's `.sha256` file with the output of `Get-FileHash -LiteralPath 'DayBox-0.2.0-win-x64.zip' -Algorithm SHA256`.
- Open **Settings → About DayBox** to see the version and license or check for updates. To upgrade from v0.1.0 to v0.2.0, exit DayBox and extract the entire new ZIP into an empty, dedicated `DayBox` folder once. DayBox reads your existing schedules and settings when you run it under the same Windows account.

## Tabs and features

| Tab | What you can do |
| --- | --- |
| **Home** | Arrange today's schedule, a clock, weather, favorites, notes, and other widgets. Use the suggested layout or edit it yourself. DayBox stores layouts for wide and narrow panels independently. |
| **Calendar** | Browse a continuous view of several weeks around today or switch to a monthly view. The continuous view shows month boundaries, and you can set the first day of the week, background, fonts, and highlight colors. |
| **Deck** | Launch installed apps, portable executables, documents, folders, and websites. Open several targets in order with a project launcher, and customize tile icons, colors, and order. |
| **Custom tabs** | Add tabs for work, monitoring, or any other set of widgets. Each tab has its own widgets and layout. DayBox supports light, dark, and system themes. |

![DayBox storyboard showing a calendar month boundary and a grid of launch tiles](docs/showcase/daybox-calendar-deck.png)

## Widgets and integrations

| Use | Widgets and requirements |
| --- | --- |
| Daily planning | **Today's Schedule**, **Clock**, **Favorites**, and **Sticky Notes**. Today's Schedule reads from Calendar, and Favorites reads from Deck. |
| Development and PC monitoring | **AI Usage** shows usage and sessions for connected Codex and Claude Code. **PC Status** and **Processes** display Windows metrics such as CPU, memory, and dedicated GPU usage where available. |
| Devices | **Display Brightness** controls supported monitors with sliders and hotkeys. **Wireless Device Battery** supports Bluetooth devices that report a battery level to Windows and selected USB receivers. |
| Playback and audio | **Media** controls compatible Windows media sessions. **Default Audio Device** lets you choose your output and input devices. |
| Weather, maps, and smart home | **Weather** shows Open-Meteo forecasts after you allow location access. **Naver Maps** and **SmartThings** use the WebView2 Runtime and an internet connection. SmartThings requires a Samsung account. |

If WebView2 is missing from the PC, install it from the [official Microsoft download page](https://developer.microsoft.com/en-us/microsoft-edge/webview2/#download).

[AI Usage setup (Korean)](docs/ai-agent-widget.md) · [Supported devices and widget details (Korean)](docs/개발설계서.md)

## Data management

DayBox stores schedules and settings in `%LOCALAPPDATA%\DayBox` by default. Open **Settings → 데이터** (Data) to back up data or transfer schedules.

| File | Contents and use |
| --- | --- |
| `.daybox` | Full backup of the DayBox database, including schedules, Deck, home widgets, and screen settings. Use it to restore the same PC. DayBox makes at most one automatic backup per day and keeps the seven most recent successful backups. |
| `.daybox-schedules` | Schedule-only transfer to another PC. It includes event text, times, D-Day, reminders, and monthly recurrence. Importing replaces schedules on the receiving PC and keeps its existing Deck and screen settings. |

DayBox saves a local backup before restoring or importing schedules. Store full backups in a trusted location because they contain schedules and settings.

Full backups omit Windows startup registration, WebView2 sign-in sessions, and the original files that Deck shortcuts point to. When moving recurring events, use versions that support recurrence on both PCs.

## Run from source

You need Windows and the .NET 10 SDK.

```powershell
dotnet run --project src/DayBox/DayBox.csproj
```

Open `DayBox.slnx` or run `dotnet build` from the repository root to build the app and its tests.

- `src/DayBox/` — Windows app source and assets
- `Storyboard/` — interactive browser demo and design reference
- `Tests/` — automated checks for the app and storyboard
- `docs/` — design, implementation checklist, and integration guides

Open `Storyboard/index.html` in a browser to try the screens with sample data. [Storyboard guide (Korean)](Storyboard/README.md) · [Design notes (Korean)](docs/개발설계서.md) · [Implementation checklist (Korean)](docs/구현기능_체크리스트.md)

## Credits

- [PhoneBox](https://github.com/ersinkoc/phonebox) inspired the dashboard and launch tiles. CalendarTask inspired the date-first calendar workflow. [PhoneBox attribution](docs/phonebox-v0.9.32/LICENSE.txt)
- DayBox uses the NanumSquare typeface. [Font license](src/DayBox/Assets/Fonts/NanumSquare-OFL.txt)

## License

DayBox is distributed under the [MIT License](LICENSE.txt). Bundled libraries, fonts, and reference images follow their respective licenses. [Third-party notices](docs/third-party-notices.txt) · [PhoneBox reference image license](docs/phonebox-v0.9.32/LICENSE.txt)
