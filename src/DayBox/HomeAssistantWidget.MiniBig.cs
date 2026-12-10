using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DayBox;

internal sealed partial class HomeAssistantWidget
{
    private static bool ShowMiniBigSetup(Window owner, HomeAssistantClient source)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("미니빅 연결하기", form, 500, owner);
        using var lifetime = new CancellationTokenSource();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        var busy = false;
        window.Closed += (_, _) => { timer.Stop(); lifetime.Cancel(); };
        form.Children.Add(TileSurface(new StackPanel { Children =
        {
            Label("Marketplace에서 MiniBig을 설치하세요. 재시작 안내가 나오면 Home Assistant를 재시작하세요.", true),
            PageButton("설치 페이지 열기", source.MiniBigInstallPage)
        } }));

        var status = Label("", true);
        var detail = Label("", true);
        var addresses = WindowsBluetoothBridge.LocalAddresses();
        var addressHint = addresses.Length == 0 ? WindowsBluetoothBridge.HostName : $"{WindowsBluetoothBridge.HostName} 또는 {addresses}";
        var login = new CheckBox { Content = "Windows 로그인 시 브리지 시작", Margin = new Thickness(0, 8, 0, 0),
            IsChecked = !WindowsBluetoothBridge.IsInstalled || WindowsBluetoothBridge.StartsAtLogin };
        var install = new Button { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
        var copy = CalendarDialogs.DialogButton("암호화 키 복사", () =>
        {
            try
            {
                Clipboard.SetText(WindowsBluetoothBridge.ReadKey());
                error.Text = "ESPHome 등록 화면에 붙여넣을 암호화 키를 복사했습니다.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ExternalException)
            { error.Text = "암호화 키를 복사하지 못했습니다. 다시 눌러 보세요."; }
        });
        var esphome = PageButton("ESPHome 연결 열기", source.Page("config/integrations/dashboard/add?domain=esphome"));
        var bridgeButtons = new WrapPanel { Children = { esphome, copy } };
        install.Click += async (_, _) =>
        {
            busy = true;
            Refresh();
            status.Text = "Bluetooth 브리지를 준비하는 중입니다. Windows에서 방화벽 변경을 묻는 경우 허용하세요.";
            error.Text = "";
            try { await WindowsBluetoothBridge.InstallAndStartAsync(login.IsChecked == true, lifetime.Token); }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            { error.Text = "Windows 승인 창을 닫았습니다. 설치 또는 실행 버튼을 눌러 다시 진행할 수 있습니다."; }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
            { error.Text = "Windows가 브리지 실행을 차단했습니다. Windows 보안 알림을 확인하세요."; }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or Win32Exception)
            { error.Text = ex is IOException ? ex.Message : "Bluetooth 브리지를 설치하지 못했습니다. Windows Bluetooth와 네트워크 연결을 확인한 뒤 다시 시도하세요."; }
            finally
            {
                busy = false;
                if (!lifetime.IsCancellationRequested) Refresh();
            }
        };
        form.Children.Add(TileSurface(new StackPanel { Children =
        {
            Label("이 PC의 Bluetooth를 쓰려면 브리지를 설치하세요. Home Assistant에 이미 Bluetooth가 연결돼 있으면 다음 단계로 넘어가세요.", true),
            status, login, install, detail, bridgeButtons
        } }));
        form.Children.Add(TileSurface(new StackPanel { Children =
        {
            Label("Bluetooth 연결 후 발견된 푸시미니를 선택하세요.", true),
            PageButton("기기 등록 열기", source.MiniBigRegistrationPage)
        } }));
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "기기 목록 갱신", () => window.DialogResult = true);
        timer.Tick += (_, _) => Refresh();
        Refresh();
        timer.Start();
        return window.ShowDialog() == true;

        Button PageButton(string caption, Uri page)
        {
            var button = CalendarDialogs.DialogButton(caption, () => TryOpenSetupPage(page, error));
            button.HorizontalAlignment = HorizontalAlignment.Left;
            return button;
        }

        void Refresh()
        {
            if (busy) { install.IsEnabled = login.IsEnabled = false; return; }
            var installed = WindowsBluetoothBridge.IsInstalled;
            var (running, connected, _) = WindowsBluetoothBridge.ReadStatus();
            var migrated = WindowsBluetoothBridge.UsesExistingConfiguration;
            status.Text = connected ? "Home Assistant에 Bluetooth 브리지가 연결됐습니다." : running ?
                "브리지가 실행 중입니다. ESPHome에 브리지를 등록하세요." : installed ?
                "Bluetooth 브리지가 설치돼 있습니다." : "Bluetooth 브리지가 설치돼 있지 않습니다.";
            login.Visibility = migrated ? Visibility.Collapsed : Visibility.Visible;
            login.IsEnabled = true;
            install.IsEnabled = !running || !migrated;
            install.Content = running ? "로그인 시 시작 설정 적용" : installed ? "Bluetooth 브리지 실행" : "Bluetooth 브리지 설치 및 실행";
            detail.Text = migrated ? "이미 등록한 ESPHome 연결을 사용합니다." :
                $"검색되지 않으면 {addressHint}와 포트 6053을 입력하고 암호화 키를 붙여넣으세요.";
            detail.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            bridgeButtons.Visibility = running && (!migrated || !connected) ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
