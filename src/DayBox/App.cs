using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Forms = System.Windows.Forms;

namespace DayBox;

internal sealed class App : Application
{
    internal static FontFamily UiFont => (FontFamily)Current.Resources["DayBoxFont"];
    internal static FontFamily UiSemiBold => (FontFamily)Current.Resources["DayBoxSemiBold"];
    internal static ResourceDictionary ThemePalette { get; } = new();
    private static bool? usesLightTheme;

    internal static Brush ThemeBrush(string key) => (Brush)Current.FindResource(key);

    internal static bool ApplyTheme(DayBoxTheme theme)
    {
        var light = theme == DayBoxTheme.Light || theme == DayBoxTheme.System &&
            Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 1;
        if (usesLightTheme == light) return false;
        if (usesLightTheme is null) Current.Resources.MergedDictionaries.Add(ThemePalette);
        usesLightTheme = light;
        Set("PanelBrush", "#F3F2F8", "#181A1C");
        Set("CalendarEventBrush", "#343344", "#E0E3E7");
        Set("CalendarWeekendBrush", "#EBE8F5", "#30303D");
        Set("CalendarSaturdayBrush", "#285487", "#A5D9FA");
        Set("CalendarSundayBrush", "#A32E44", "#FFAAB7");
        Set("CardBrush", "#FFFFFF", "#232629");
        Set("RaisedBrush", "#E9E7F1", "#282C30");
        Set("OutlineBrush", "#CFCCDC", "#3B4148");
        Set("TextBrush", "#252438", "#F1F2F4");
        Set("MutedBrush", "#53536A", "#B2BAC4");
        Set("AccentBrush", "#694EAF", "#B7A3F1");
        Set("WidgetSkyBrush", "#23688E", "#A5D9FA");
        Set("WidgetAmberBrush", "#7E5114", "#F4D49F");
        Set("OnAccentBrush", "#FFFFFF", "#211933");
        Set("SelectionBrush", "#EEE8F8", "#362D48");
        Set("TraySelectionBrush", "#EAECEF", "#383C41");
        Set("FocusBrush", "#7254B6", "#A890EE");
        Set("SuccessBrush", "#21674F", "#A2DFC8");
        Set("SuccessFill", "#D8F0E5", "#224239");
        Set("ErrorBrush", "#A32E44", "#FFAAB7");
        Set("ScrollBrush", "#A0A8B2", "#6E7681");
        return true;

        void Set(string key, string lightColor, string darkColor) =>
            ThemePalette[key] = ProductPanel.BrushFrom(light ? lightColor : darkColor);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--remove-bluetooth-bridge"])
        {
            try { WindowsBluetoothBridge.RemoveInstalledAsync().GetAwaiter().GetResult(); }
            catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
            { Environment.ExitCode = 1; }
            return;
        }
        if (args is ["--apply-update", var stage])
        {
            try { Environment.ExitCode = PortableUpdateWorker.Apply(stage); }
            catch (Exception ex) when (PortableUpdateWorker.IsExpected(ex))
            {
                Environment.ExitCode = 1;
                if (Directory.Exists(Path.Combine(stage, "previous")))
                    MessageBox.Show(ex.Message, "DayBox 업데이트", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return;
        }
        if (args is ["--write-portable-manifest"])
        {
            try { PortableUpdatePackage.WriteManifest(PortableUpdateWorker.InstallRoot); }
            catch (Exception ex) when (PortableUpdateWorker.IsExpected(ex))
            {
                Console.Error.WriteLine(ex.Message);
                Environment.ExitCode = 1;
            }
            return;
        }
        var supervised = args is ["--update-start", _];
        try
        {
            if (TryCaptureClaude(args)) return;
            var update = supervised ? PortableUpdateWorker.ReadStartup(args[1]) : null;
            var isolated = update?.Isolated ?? args is ["--data-directory", _];
            var directory = !supervised && isolated ? args[1]
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DayBox");
            var path = update?.Database ?? Path.GetFullPath(Path.Combine(directory, "daybox.db"));
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())));
            Mutex singleton;
            bool first;
            using (var updateGate = supervised ? null : PortableUpdateWorker.TryEnterStartup(PortableUpdateWorker.InstallRoot, path))
            {
                if (!supervised && updateGate is null) return;
                singleton = new Mutex(true, $@"Local\DayBox.{key}", out first);
            }
            using var appLifetime = singleton;
            if (!first) return;
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var fontsDirectory = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts") + Path.DirectorySeparatorChar);
            app.Resources["DayBoxFont"] = new FontFamily(fontsDirectory, "./#NanumSquare");
            app.Resources["DayBoxSemiBold"] = new FontFamily(fontsDirectory, "./#NanumSquare Bold");
            app.Resources["DayBoxBold"] = new FontFamily(fontsDirectory, "./#NanumSquare ExtraBold");
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DayBox;component/Theme.xaml", UriKind.Relative) });
            if (!CalendarStore.CheckStartupDatabase(path))
            {
                if (supervised) { Environment.ExitCode = 1; return; }
                if (!StartupRecoveryDialog.Show(path)) return;
            }
            app.RunPanel(path, allowLoginRegistration: !isolated, update);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidDataException or UnauthorizedAccessException or
                                   InvalidOperationException or SqliteException or JsonException or ArgumentException)
        {
            if (supervised) { Environment.ExitCode = 1; return; }
            if (Current?.Resources.Contains("DayBoxFont") == true) CalendarDialogs.Alert("시작 오류", ex.Message);
            else MessageBox.Show(ex.Message, "DayBox 시작 오류", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static bool TryCaptureClaude(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "";
        if (mode is not ("--claude-status-line" or "--claude-hook")) return false;
        try
        {
            var directory = args is [_, "--data-directory", var testDirectory] ? testDirectory :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DayBox");
            using var payload = JsonDocument.Parse(Console.In.ReadToEnd());
            var hook = mode == "--claude-hook";
            if (!ClaudeAgentBridge.Capture(Path.Combine(directory, "AgentObservations"), payload.RootElement, hook, DateTimeOffset.UtcNow))
                Environment.ExitCode = 1;
            else if (!hook)
                Console.WriteLine("Claude Code · DayBox");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Environment.ExitCode = 1;
        }
        return true;
    }

    private static async Task StartLocalServiceAsync(string name, Func<Task> start, CancellationToken token)
    {
        try { await start(); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (HomeAssistantSetup.IsSetupError(ex) ||
            ex is InvalidDataException or CryptographicException or JsonException or System.Runtime.InteropServices.COMException)
        {
            Trace.TraceWarning("{0} 자동 시작 실패 ({1})", name, ex.GetType().Name);
        }
    }

    private void RunPanel(string path, bool allowLoginRegistration, PortableUpdateWorker? startupUpdate)
    {
        using var store = new CalendarStore(path);
        using var updates = new PortableUpdateController(path, !allowLoginRegistration, Shutdown);
        using var localServices = new CancellationTokenSource();
        if (startupUpdate is not null) updates.SetStartupMessage(startupUpdate.StartupMessage);
        ApplyTheme(store.ReadTheme().Mode);
        var panel = new ProductPanel(store) { Updates = updates };
        var appearance = store.ReadAppearance();
        using var host = new DesktopTile("DayBox.Panel", panel);
        panel.ConnectDesktop(host, appearance);
        using var trayRenderer = new TrayMenuRenderer();
        using var menu = new TrayMenu(trayRenderer);
        using var settingsMenu = new TrayMenu(trayRenderer);
        using var trayIconResource = GetResourceStream(new Uri("/DayBox;component/Assets/daybox.ico", UriKind.Relative)).Stream;
        using var trayIcon = new System.Drawing.Icon(trayIconResource);
        using var tray = new Forms.NotifyIcon { Text = "DayBox", Icon = trayIcon, ContextMenuStrip = menu, Visible = true };
        var visibility = menu.AddItem("패널 숨기기", "M3 5h18v14H3z M3 10h18 M9 10v9");
        var pendingReminders = new Queue<Schedule>();
        Schedule? activeReminder = null;
        var reminderCheckedAt = DateTime.Now;
        var notificationExpiresAt = DateTime.MinValue;
        tray.BalloonTipClosed += (_, _) => ReleaseNotification();
        tray.BalloonTipClicked += (_, _) =>
        {
            var schedule = activeReminder;
            ReleaseNotification();
            if (schedule is null) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (store.FindSchedule(schedule.Id)?.OccurrenceAt(schedule.Start) == schedule)
                    ShowAndOpen(() => panel.OpenScheduleFromReminder(schedule.Id, schedule.Start));
            });
        };
        var editPlacement = menu.AddItem("위치 및 크기 편집", DayBoxIcons.Move, () => ShowAndOpen(panel.OpenLayoutEditor, cancelLayout: false));
        var resetPlacement = menu.AddItem("위치·크기 초기화", DayBoxIcons.Refresh, () => ShowAndOpen(panel.ResetPlacement));
        menu.Items.Add(new Forms.ToolStripSeparator());
        var settings = menu.AddItem("설정", DayBoxIcons.Gear);
        settings.DropDown = settingsMenu;
        settings.DropDownDirection = Forms.ToolStripDropDownDirection.Left;
        settingsMenu.AddItem("달력 설정", DayBoxIcons.Calendar, () => ShowAndOpen(panel.OpenSettings));
        settingsMenu.AddItem("Deck 설정", DayBoxIcons.Grid, () => ShowAndOpen(panel.OpenDeckSettings));
        settingsMenu.AddItem("데이터", DayBoxIcons.Database, () => ShowAndOpen(panel.OpenDataSettings));
        settingsMenu.AddItem("About DayBox", DayBoxIcons.Info, () => panel.OpenAbout());
        settingsMenu.Items.Add(new Forms.ToolStripSeparator());
        var startup = settingsMenu.AddItem("Windows 로그인 시 시작", DayBoxIcons.Monitor);
        startup.Click += (_, _) => ToggleLoginStartup();
        var updateNotice = menu.AddItem("DayBox 업데이트", DayBoxIcons.Download, () => panel.OpenAbout());
        updateNotice.Visible = false;
        updates.Changed += () =>
        {
            updateNotice.Visible = updates.Release is not null;
            if (updates.Release is { } release) updateNotice.Text = $"DayBox {release.Version} 업데이트";
        };
        updates.AutomaticOffer += _ =>
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(panel.ShowStartupUpdate));
        menu.AddItem("DayBox 종료", DayBoxIcons.Power, Shutdown);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var reconnect = menu.AddItem("바탕화면 연결 대기 · 다시 연결", DayBoxIcons.Refresh);
        var connectedStatus = menu.AddItem("바탕화면 연결됨", "");
        connectedStatus.Enabled = false;
        reconnect.Click += (_, _) => Reconnect(notify: true);
        visibility.Click += (_, _) => TogglePanel();
        tray.DoubleClick += (_, _) => TogglePanel();
        panel.HideRequested += TogglePanel;
        panel.QuitRequested += Shutdown;
        panel.LoginStartupRequested += ToggleLoginStartup;
        panel.RestoredStateChanged += ApplyVisibility;
        RefreshLoginStartup();
        Reconnect();
        var desktopTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        desktopTimer.Tick += (_, _) =>
        {
            if (host.IsConnected) RestorePlacement(displayChanged: false);
            else Reconnect();
        };
        desktopTimer.Start();
        var backupQueued = false;
        var panelBackupTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        panelBackupTimer.Tick += (_, _) => QueueBackup(false);
        store.DataSaved += QueueBackup;
        var backupTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        backupTimer.Tick += (_, _) => store.CheckAutomaticBackup(DateTime.Now);
        backupTimer.Start();
        var reminderTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
        reminderTimer.Tick += (_, _) => CheckReminders();
        reminderTimer.Start();
        QueueBackup(false);
        if (startupUpdate is not null)
            Dispatcher.BeginInvoke(() => startupUpdate.AcknowledgeStartup(), DispatcherPriority.Send);
        else if (store.ReadUpdatePreference().CheckAtStartup)
            Dispatcher.BeginInvoke(new Action(() => _ = updates.CheckAsync(manual: false)), DispatcherPriority.Background);
        if (allowLoginRegistration)
        {
            var profilePath = store.HomeAssistantProfilePath;
            var token = localServices.Token;
            _ = Task.Run(() => StartLocalServiceAsync("Home Assistant", () => HomeAssistantSetup.StartConfiguredMachineAsync(profilePath, token), token), token);
            _ = Task.Run(() => StartLocalServiceAsync("Bluetooth 브리지", () =>
            {
                WindowsBluetoothBridge.StartExisting(token);
                return Task.CompletedTask;
            }, token), token);
        }
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
        try { Run(); }
        finally
        {
            localServices.Cancel();
            desktopTimer.Stop();
            backupTimer.Stop();
            panelBackupTimer.Stop();
            reminderTimer.Stop();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
        }
        store.CheckAutomaticBackup(DateTime.Now);

        void QueueBackup(bool panelStateOnly)
        {
            panelBackupTimer.Stop();
            if (backupQueued) return;
            if (panelStateOnly)
            {
                panelBackupTimer.Start();
                return;
            }

            backupQueued = true;
            Dispatcher.BeginInvoke(() =>
            {
                backupQueued = false;
                store.CheckAutomaticBackup(DateTime.Now);
            }, DispatcherPriority.Background);
        }

        void CheckReminders()
        {
            panel.RefreshCalendarDate();
            var now = DateTime.Now;
            if (now <= reminderCheckedAt) return;
            foreach (var schedule in store.ReadReminders(reminderCheckedAt, now))
                pendingReminders.Enqueue(schedule);
            reminderCheckedAt = now;

            if (now < notificationExpiresAt) return;
            while (pendingReminders.TryDequeue(out var schedule))
            {
                if (schedule.End <= now || store.FindSchedule(schedule.Id)?.OccurrenceAt(schedule.Start) != schedule) continue;

                var title = schedule.Text.Split('\n')[0].TrimEnd();
                var when = schedule.AllDay ? $"{schedule.Start:M월 d일} · 종일" : $"{schedule.Start:M월 d일 HH:mm}";
                ShowNotification("DayBox 일정 알림", $"{title}\n{when}", Forms.ToolTipIcon.Info, schedule);
                break;
            }
        }

        void ShowNotification(string title, string message, Forms.ToolTipIcon icon, Schedule? schedule = null)
        {
            activeReminder = schedule;
            notificationExpiresAt = DateTime.Now.AddSeconds(35);
            tray.ShowBalloonTip(10000, title, message, icon);
        }

        void ReleaseNotification()
        {
            activeReminder = null;
            notificationExpiresAt = DateTime.MinValue;
        }

        void Reconnect(bool notify = false)
        {
            if (host.IsConnected) return;
            panel.CancelLayout();
            try
            {
                host.Connect(panel.SavedAppearance);
                ApplyVisibility();
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                if (notify && activeReminder is null) ShowNotification("DayBox 바탕화면 연결", ex.Message, Forms.ToolTipIcon.Warning);
            }
            var connected = host.IsConnected;
            editPlacement.Enabled = resetPlacement.Enabled = connected;
            reconnect.Available = !connected;
            connectedStatus.Available = connected;
            tray.Text = connected ? "DayBox" : "DayBox · 바탕화면 연결 대기";
        }

        void TogglePanel()
        {
            panel.CancelLayout();
            if (panel.SavePanelVisibility(!panel.PanelVisible)) ApplyVisibility();
        }

        void ShowAndOpen(Action open, bool cancelLayout = true)
        {
            if (!panel.PanelVisible && !panel.SavePanelVisibility(true)) return;
            if (cancelLayout) panel.CancelLayout();
            ApplyVisibility();
            open();
        }

        void ApplyVisibility()
        {
            var visible = panel.PanelVisible;
            host.SetVisible(visible);
            panel.SetPanelVisible(visible);
            visibility.Text = visible ? "패널 숨기기" : "패널 표시";
        }

        void RefreshLoginStartup()
        {
            startup.Enabled = panel.CanChangeLoginStartup = allowLoginRegistration;
            if (!allowLoginRegistration) return;
            try { startup.Checked = panel.IsLoginStartupEnabled = LoginStartup.IsEnabled(); }
            catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
            {
                startup.Enabled = panel.CanChangeLoginStartup = false;
            }
        }

        void ToggleLoginStartup()
        {
            if (!allowLoginRegistration) return;
            try { LoginStartup.SetEnabled(!LoginStartup.IsEnabled()); }
            catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException or InvalidOperationException)
            {
                CalendarDialogs.Alert("로그인 자동 시작", ex.Message);
            }
            RefreshLoginStartup();
        }

        void DisplayChanged(object? sender, EventArgs args) => Dispatcher.BeginInvoke(() =>
        {
            panel.RefreshBrightnessOnDisplayChanged();
            RestorePlacement(displayChanged: true);
        });

        void RestorePlacement(bool displayChanged)
        {
            try { panel.RestorePlacement(refreshDisplay: displayChanged); }
            catch (Win32Exception ex)
            {
                if (displayChanged && activeReminder is null) ShowNotification("DayBox 배치 복원", ex.Message, Forms.ToolTipIcon.Error);
            }
        }
    }
}
