using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DayBox;

internal sealed class WebPanelWidget : Border, IDisposable
{
    private readonly WebWidgetSite site;
    private readonly string profileDirectory;
    private readonly Grid surface = new() { ClipToBounds = true };
    private readonly TextBlock notice = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10), Visibility = Visibility.Collapsed };
    private readonly Button windowButton;
    private IWebView2? web;
    private Window? browserWindow;
    private Window? signInWindow;
    private Uri currentPage;
    private bool active;
    private bool attempted;
    private bool restoreBrowserWindow;
    private bool useSeparateWindow = RenderCapability.Tier == 0;

    public Guid TabId { get; }

    public WebPanelWidget(Guid tabId, WebWidgetSite site, string profileDirectory)
    {
        TabId = tabId;
        this.site = site;
        currentPage = site.Home;
        this.profileDirectory = profileDirectory;
        SetResourceReference(StyleProperty, "PanelCard");

        var content = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var refresh = CalendarDialogs.DialogButton("새로고침", Refresh);
        refresh.Content = DayBoxIcons.Draw(DayBoxIcons.Refresh, 13);
        refresh.ToolTip = "새로고침";
        refresh.MinWidth = 28;
        AutomationProperties.SetName(refresh, "새로고침");
        actions.Children.Add(refresh);
        var open = CalendarDialogs.DialogButton("브라우저로 열기", OpenBrowser);
        DayBoxIcons.SetButtonLabel(open, "브라우저로 열기", DayBoxIcons.External);
        actions.Children.Add(open);
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        var title = DayBoxIcons.Label(site.Title, site.Symbol);
        title.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, 16.0);
        title.SetValue(System.Windows.Documents.TextElement.FontWeightProperty, FontWeights.Bold);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(notice, Dock.Bottom);
        notice.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        AutomationProperties.SetLiveSetting(notice, AutomationLiveSetting.Polite);
        content.Children.Add(header);
        content.Children.Add(notice);
        content.Children.Add(surface);
        windowButton = CalendarDialogs.DialogButton(site.WindowButton, OpenWebWindow);
        windowButton.HorizontalAlignment = HorizontalAlignment.Center;
        windowButton.VerticalAlignment = VerticalAlignment.Center;
        windowButton.ToolTip = "이 Windows 환경에서는 웹페이지를 별도 창으로 열 수 있습니다.";
        windowButton.Visibility = Visibility.Collapsed;
        surface.Children.Add(windowButton);
        Child = content;
        Loaded += (_, _) => Start();
    }

    public void SetActive(bool enabled)
    {
        if (active == enabled) return;
        active = enabled;
        if (enabled)
        {
            Start();
            if (restoreBrowserWindow) browserWindow?.Show();
            restoreBrowserWindow = false;
            signInWindow?.Show();
        }
        else if (site.KeepsSession)
        {
            restoreBrowserWindow = browserWindow?.IsVisible == true;
            browserWindow?.Hide();
            signInWindow?.Hide();
        }
        else CloseBrowser();
    }

    private void Start()
    {
        if (!active || !IsLoaded || attempted) return;
        attempted = true;
        SetNotice("웹페이지를 불러오는 중…");
        if (useSeparateWindow)
        {
            ShowWindowOption();
            return;
        }
        var view = new CompositionView(FallBackToSeparateWindow);
        Connect(view, view, surface);
    }

    private void Connect(IWebView2 view, FrameworkElement element, Panel host)
    {
        AutomationProperties.SetName(element, site.Title + " 웹");
        web = view;
        host.Children.Add(element);
        _ = InitializeAsync(view);
    }

    private void OpenWebWindow()
    {
        if (!active || !useSeparateWindow) return;
        if (browserWindow is { } existing)
        {
            existing.Show();
            existing.Activate();
            return;
        }
        var host = new Grid();
        var window = new Window
        {
            Title = "DayBox · " + site.Title, Width = 950, Height = 665, MinWidth = 360, MinHeight = 350,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = host
        };
        browserWindow = window;
        window.Closing += (_, args) =>
        {
            if (!site.KeepsSession || browserWindow != window) return;
            args.Cancel = true;
            window.Hide();
        };
        window.Closed += (_, _) =>
        {
            if (browserWindow != window) return;
            browserWindow = null;
            CloseBrowser();
            if (active) ShowWindowOption();
        };
        var view = new WebView2();
        window.Show();
        Connect(view, view, host);
    }

    private void ShowWindowOption()
    {
        SetNotice("");
        windowButton.Visibility = Visibility.Visible;
    }

    private void SetNotice(string text)
    {
        notice.Text = text;
        notice.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void FallBackToSeparateWindow(CompositionView view)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (web != view) return;
            CloseBrowser();
            useSeparateWindow = true;
            ShowWindowOption();
        });
    }

    private sealed class CompositionView : WebView2CompositionControl
    {
        private readonly Action<CompositionView> fallback;

        static CompositionView()
        {
            // SDK의 인스턴스 Loaded 처리보다 먼저 해당 컨트롤의 오류만 추적
            EventManager.RegisterClassHandler(typeof(CompositionView), LoadedEvent, new RoutedEventHandler((sender, _) =>
            {
                var view = (CompositionView)sender;
                view.Dispatcher.UnhandledException += view.HandleLoadFailure;
            }));
        }

        public CompositionView(Action<CompositionView> fallback)
        {
            this.fallback = fallback;
            Loaded += (_, _) => StopTrackingLoadFailure();
        }

        public override void OnApplyTemplate()
        {
            try { base.OnApplyTemplate(); }
            catch (COMException ex) when (IsCompositionFailure(ex)) { fallback(this); }
        }

        private void HandleLoadFailure(object sender, DispatcherUnhandledExceptionEventArgs args)
        {
            StopTrackingLoadFailure();
            if (args.Handled || !IsCompositionFailure(args.Exception)) return;
            args.Handled = true;
            fallback(this);
        }

        public void StopTrackingLoadFailure() => Dispatcher.UnhandledException -= HandleLoadFailure;

        private static bool IsCompositionFailure(Exception exception) => exception is COMException &&
            exception.StackTrace?.Contains("WebView2CompositionControl.TryInitializeD3DImage", StringComparison.Ordinal) == true;
    }

    private async Task InitializeAsync(IWebView2 view)
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profileDirectory);
            if (web != view) return;
            await view.EnsureCoreWebView2Async(environment);
            if (web != view) return;
            var core = view.CoreWebView2;
            ApplyWebPolicy(core);
            core.NavigationCompleted += (_, args) =>
            {
                if (web != view) return;
                SetNotice(args.IsSuccess ? "" : "웹페이지를 불러오지 못했습니다. 새로고침하거나 브라우저로 여세요.");
            };
            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (site.AllowsSignInPopup(args.Uri, args.IsUserInitiated))
                    _ = OpenSignInAsync(core, args);
                else if (args.IsUserInitiated && site.AllowsNavigation(args.Uri, out var address))
                    core.Navigate(address!.AbsoluteUri);
            };
            core.PermissionRequested += (sender, args) =>
            {
                args.SavesInProfile = false;
                args.State = CoreWebView2PermissionState.Deny;
                if (web != view || args.PermissionKind != CoreWebView2PermissionKind.Geolocation || !site.AllowsLocation(args.Uri)) return;
                var deferral = args.GetDeferral();
                Dispatcher.BeginInvoke(() =>
                {
                    using (deferral)
                    {
                        if (web == view && CalendarDialogs.Confirm("위치 권한", $"{site.Title}에서 이 PC의 위치를 사용하도록 허용할까요?",
                            "허용", browserWindow) && web == view)
                            args.State = CoreWebView2PermissionState.Allow;
                    }
                });
            };
            core.ProcessFailed += (_, args) =>
            {
                if (web != view || args.ProcessFailedKind is not
                    (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)) return;
                Dispatcher.BeginInvoke(() =>
                {
                    if (web != view) return;
                    CloseBrowser();
                    attempted = true;
                    SetNotice("웹페이지가 중단됐습니다. 새로고침하거나 브라우저로 여세요.");
                });
            };
            core.Navigate(currentPage.AbsoluteUri);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or IOException or
            UnauthorizedAccessException or Win32Exception or ArgumentException or NotSupportedException or WebView2RuntimeNotFoundException)
        {
            if (web != view) return;
            CloseBrowser();
            attempted = true;
            SetNotice(ex is WebView2RuntimeNotFoundException
                ? "WebView2 런타임이 필요합니다. 기본 브라우저에서 열 수 있습니다."
                : "웹페이지를 시작하지 못했습니다. 새로고침하거나 브라우저로 여세요.");
        }
    }

    private void ApplyWebPolicy(CoreWebView2 core, bool signIn = false)
    {
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.NavigationStarting += (sender, args) => args.Cancel =
            !(signIn && args.Uri == "about:blank") && !site.AllowsNavigation(args.Uri, out _);
        core.DownloadStarting += (_, args) => args.Cancel = true;
        core.LaunchingExternalUriScheme += (_, args) => args.Cancel = true;
    }

    private async Task OpenSignInAsync(CoreWebView2 opener, CoreWebView2NewWindowRequestedEventArgs args)
    {
        using var deferral = args.GetDeferral();
        if (!active) return;
        if (signInWindow is { } existing)
        {
            existing.Activate();
            return;
        }

        var browser = new WebView2();
        var window = new Window
        {
            Title = "DayBox · 삼성 계정 로그인", Width = 520, Height = 720, MinWidth = 360, MinHeight = 420,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = browser
        };
        signInWindow = window;
        window.Closed += (_, _) =>
        {
            if (signInWindow == window) signInWindow = null;
            browser.Dispose();
        };
        try
        {
            window.Show();
            await browser.EnsureCoreWebView2Async(opener.Environment);
            if (signInWindow != window) return;
            var core = browser.CoreWebView2;
            ApplyWebPolicy(core, signIn: true);
            core.PermissionRequested += (_, request) =>
            {
                request.SavesInProfile = false;
                request.State = CoreWebView2PermissionState.Deny;
            };
            core.NewWindowRequested += (_, request) => request.Handled = true;
            core.WindowCloseRequested += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                if (signInWindow == window) window.Close();
            });
            args.NewWindow = core;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or Win32Exception or ArgumentException)
        {
            if (signInWindow != window) return;
            window.Close();
            SetNotice("삼성 로그인 창을 열지 못했습니다. 새로고침하거나 기본 브라우저에서 여세요.");
        }
    }

    private void Refresh()
    {
        if (web?.CoreWebView2 is { } core)
        {
            SetNotice("웹페이지를 불러오는 중…");
            core.Reload();
        }
        else if (web is null)
        {
            attempted = false;
            if (useSeparateWindow) OpenWebWindow();
            else Start();
        }
    }

    private void OpenBrowser()
    {
        var open = site.BrowserAddress(web?.Source ?? currentPage);
        try { using var process = Process.Start(new ProcessStartInfo(open.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        { SetNotice("기본 브라우저를 열지 못했습니다."); }
    }

    private void CloseBrowser()
    {
        signInWindow?.Close();
        if (web is { } view)
        {
            currentPage = site.ResumeAddress(view.Source ?? currentPage);
            web = null;
            if (view is CompositionView composition)
            {
                composition.StopTrackingLoadFailure();
                surface.Children.Remove(composition);
                composition.Dispose();
            }
            else if (view is WebView2 standard) standard.Dispose();
        }
        var window = browserWindow;
        browserWindow = null;
        window?.Close();
        attempted = false;
        restoreBrowserWindow = false;
    }

    public void Dispose()
    {
        active = false;
        CloseBrowser();
    }
}
