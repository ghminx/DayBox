<p align="center"><img src="Storyboard/assets/daybox-mark.svg" width="76" alt="DayBox logo"></p>
<h1 align="center">DayBox</h1>
<p align="center"><a href="README.md">한국어</a> · <strong>English</strong></p>
<p align="center"><strong>Your schedule, widgets, and shortcuts on your Windows desktop.</strong></p>

<p align="center">
  <a href="#quick-start"><img src="https://img.shields.io/badge/Windows%2011-x64-8d76ed?style=flat-square&amp;logo=windows11&amp;logoColor=white" alt="Windows 11 x64"></a>
  <a href="#run-from-source"><img src="https://img.shields.io/badge/.NET%2010-WPF-6b52b4?style=flat-square&amp;logo=dotnet&amp;logoColor=white" alt=".NET 10 and WPF"></a>
  <a href="https://github.com/ghminx/DayBox/releases"><img src="https://img.shields.io/badge/GitHub%20Releases-Windows%20x64-87d1bb?style=flat-square&amp;logo=github&amp;logoColor=white" alt="Windows x64 downloads on GitHub Releases"></a>
</p>

![DayBox Home storyboard with today's schedule, weather, AI Usage, and PC Status widgets](docs/showcase/daybox-cover.png)

**DayBox** is a personal dashboard for your Windows desktop. Use Home to see your schedule and PC status, Calendar to manage events, and Deck to launch the tools you use. DayBox stores your schedule and layout settings on your PC.

[Quick start](#quick-start) · [Tabs and features](#tabs-and-features) · [Widgets and integrations](#widgets-and-integrations) · [Data management](#data-management) · [Storyboard (Korean)](Storyboard/README.md)

## Quick start

1. On Windows 11 x64, run `DayBox-<version>-x64-Setup.exe` to install for your account. Exit any running copy from the tray first. For a [release](https://github.com/ghminx/DayBox/releases) that only offers the ZIP, extract the entire ZIP to a dedicated folder and run `DayBox.exe`.
2. Choose the installation folder and launch **DayBox** from the final screen or the Start menu. The .NET Desktop Runtime is included. Uninstalling through **Settings → Apps → Installed apps → DayBox** preserves schedules, settings, and backups for this Windows account.
3. Right-click the **DayBox** icon in the taskbar notification area to show or hide the panel, move and resize it, or exit.

**Already on 1.0.10?** Exit DayBox from the tray and run the latest installer again. It includes the latest fixes. The in-app update ZIP still contains the earlier 1.0.10 build, and DayBox only offers updates with higher version numbers. Reinstalling keeps your schedules and settings. [1.0.10 installer](https://github.com/ghminx/DayBox/releases/download/v1.0.10/DayBox-1.0.10-x64-Setup.exe)

- **Add an event** by clicking a date in Calendar and selecting **일정 추가** (Add event). Events can be all-day or timed and can use a D-Day countdown, a reminder, or monthly recurrence.
- Monthly events fall on the last day when the selected date is unavailable. An event set for the 31st occurs on February 28 or 29 and on April 30.
- **Add a widget** from **위젯 추가** (Add widgets) on Home. Drag an edge or corner of its card to resize it.
- **Create a shortcut** from **Deck → Deck 설정 → 버튼 추가** (Deck settings → Add button). Choose an app, file, folder, or web address.
- Windows release files are currently unsigned. SmartScreen may warn on first run, and Smart App Control or your organization's security policy may block execution. [SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) · [Smart App Control](https://support.microsoft.com/en-gb/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)
- To verify a download, run `Get-FileHash -LiteralPath '<path to downloaded file>' -Algorithm SHA256` in PowerShell and compare the result with the SHA-256 listed in the release assets.
- From v0.2.0, open **Settings → About DayBox**, check for an update, then choose **Update and restart**. Starting with v0.3.0, DayBox shows an update dialog on launch when startup checks are enabled and a newer version is available.
- From v0.1.0, exit DayBox and extract the entire new ZIP into an empty, dedicated `DayBox` folder once. DayBox reads your existing schedules and settings when you run it under the same Windows account.

## Tabs and features

| Tab | What you can do |
| --- | --- |
| **Home** | In **위젯 편집** (Edit widgets), drag a card to see a dashed outline at its drop position. Drag a card up into an occupied spot to move the cards in its way down. Drag an edge or corner to resize, then select **적용** (Apply). DayBox saves wide and narrow layouts separately. |
| **Calendar** | Browse a continuous view of several weeks around today or switch to a monthly view. The continuous view shows month boundaries, and you can set the first day of the week, background, fonts, and highlight colors. |
| **Deck** | Launch installed apps, portable executables, documents, folders, and websites. Open several targets in order with a project launcher, and customize tile icons, colors, and order. |
| **Custom tabs** | Open the pencil icon in the top bar to add tabs. Drag to reorder them, or right-click to rename or delete a tab. Each tab has its own widgets and layout. |

![DayBox storyboard showing a calendar month boundary and a grid of launch tiles](docs/showcase/daybox-calendar-deck.png)

## Widgets and integrations

| Use | Widgets and requirements |
| --- | --- |
| Daily planning | Add tasks and mark them done in **Checklist**. Use the arrows at the top right when the list spans several pages. **Today's Schedule** reads from Calendar, and **Favorites** reads from Deck. **Clock** and **Sticky Notes** are also available. |
| Development and PC monitoring | **AI Usage** shows usage and sessions for connected Codex and Claude Code. **PC Status** shows system metrics, including dedicated GPU usage where available. **Processes** shows system-wide CPU and memory usage alongside per-app figures and lets you search by app name, executable, publisher, or PID. |
| Devices | **Display Brightness** controls supported monitors with sliders and hotkeys. **Wireless Device Battery** supports Bluetooth devices that report a battery level to Windows, selected USB receivers, and a supported wired mouse. |
| Smart home | Use **Home Assistant** to control devices and check sensor readings. Hover over the status dot for details about the server, virtual machine, and bridge. Refresh reconnects and can start a supported local Home Assistant VM. To use this PC’s Bluetooth with MiniBig, install the optional bridge from **Add device → Connect MiniBig**. |
| Text snippets | Click a name in **자주 쓰는 문구** (Text snippets) to copy the full text, including line breaks. Right-click a name to edit or delete it. |
| Music and sound | Pause playback or skip tracks with **Media**. If your player supports it, you can also seek to another point in the track. Use **Default Audio Device** to choose speakers or headphones and a microphone. |
| Wake a PC | Register a computer on the same network with its wired network adapter's MAC address and send a wake signal using **Wake-on-LAN**. |
| Weather | **Weather** shows Open-Meteo forecasts after you allow location access. |

Add frequently visited sites such as Naver Maps to **Deck** as web shortcuts to open them in your browser.

[AI Usage setup (Korean)](docs/ai-agent-widget.md) · [Supported devices and widget details (Korean)](docs/개발설계서.md)

## Data management

Saving an event or applying a widget layout updates `%LOCALAPPDATA%\DayBox\daybox.db` immediately. When you switch to a new DayBox ZIP under the same Windows account, the app opens this existing data.

### Find automatic backups

- Saving an event, Deck change, tab, or widget setting refreshes today's automatic backup. Tab navigation and panel visibility changes are briefly grouped. Go to **Settings → 데이터** (Data) to see the latest backup time or error under **자동 전체 백업** (Automatic full backup).
- Paste `%LOCALAPPDATA%\DayBox\Backups\Automatic` into File Explorer to find files named `자동-YYYY-MM-DD.daybox`. DayBox keeps the seven most recent backup dates and protects files from newer DayBox versions.
- To keep a separate backup, select **전체 내보내기** (Export all data) in Data and choose where to save it.

### Transfer data to another PC

| What to transfer | On the sending PC | On the receiving PC |
| --- | --- | --- |
| **Schedules only** | Open **Settings → Data** and choose **일정 내보내기** (Export schedules) to save a `.daybox-schedules` file. | In Data, choose **일정 가져오기** (Import schedules) and select the file. This replaces its schedules and keeps its Deck, widget layouts, and screen settings. |
| **Schedules and settings** | In Data, choose **전체 내보내기** (Export all data) to save a `.daybox` file. | In Data, choose **전체 가져오기** (Import all data) and select the file. This restores schedules, Deck, custom tabs, widget layouts, sticky notes, checklists, text snippets, and screen settings. Use the same option to restore the original PC. |

Export opens the Windows Save dialog, and Import opens the Windows Open dialog. Move the file with a USB drive or a shared folder. You can also copy an existing automatic `.daybox` backup and select it in **Import all data** or **Import schedules**. Review the scope before confirming. DayBox saves the receiving PC's prior state to `%LOCALAPPDATA%\DayBox\Backups` and provides **가져오기 전으로 되돌리기** (Undo import).

Full backups omit Windows startup registration and the original files that Deck shortcuts point to. When moving recurring events, use versions that support recurrence on both PCs.

## Run from source

You need Windows and the .NET 10 SDK.

```powershell
dotnet run --project src/DayBox/DayBox.csproj
```

Run `dotnet build DayBox.slnx` from the repository root to build the app and storage tests. Run the storage, WPF, and storyboard tests separately using these commands. The storyboard tests require Node.js.

```powershell
dotnet run --project Tests/DayBox.StoreTests.csproj -c Release
dotnet run --project Tests/Wpf/DayBox.WpfTests.csproj -c Release
node --test Tests/Storyboard*.test.cjs
```

- `src/DayBox/` — Windows app source and assets
- `Storyboard/` — interactive browser demo and design reference
- `Tests/` — automated checks for the app and storyboard
- `docs/` — design, implementation checklist, and integration guides

Open `Storyboard/index.html` in a browser to try the screens with sample data. [Storyboard guide (Korean)](Storyboard/README.md) · [Design notes (Korean)](docs/개발설계서.md) · [Implementation checklist (Korean)](docs/구현기능_체크리스트.md) · [Installer build guide (Korean)](installer/README.md)

## Credits

- [PhoneBox](https://github.com/ersinkoc/phonebox) inspired the dashboard and launch tiles. CalendarTask inspired the date-first calendar workflow. [PhoneBox attribution](docs/phonebox-v0.9.32/LICENSE.txt)
- DayBox uses the NanumSquare typeface. [Font license](src/DayBox/Assets/Fonts/NanumSquare-OFL.txt)

## License

DayBox is distributed under the [MIT License](LICENSE.txt). Bundled libraries, fonts, and reference images follow their respective licenses. [Third-party notices](docs/third-party-notices.txt) · [PhoneBox reference image license](docs/phonebox-v0.9.32/LICENSE.txt)
