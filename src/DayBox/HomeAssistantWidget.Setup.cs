using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DayBox;

internal sealed partial class HomeAssistantWidget
{
    private static void InitializeServerSetup(Window window, TextBox address, StackPanel host, CancellationToken token)
    {
        var status = Label("Home Assistant를 찾는 중…", true);
        var actions = new WrapPanel();
        var content = new StackPanel { Children = { status, actions } };
        var card = TileSurface(content);
        card.Margin = new Thickness(0, 0, 0, 10);
        host.Children.Add(card);
        window.Loaded += (_, _) => Check();

        async void Check(bool serverOnly = false)
        {
            actions.Children.Clear();
            status.Text = "Home Assistant를 찾는 중…";
            var previousAddress = address.Text;
            string? virtualBox = null;
            try
            {
                if (await HomeAssistantSetup.FindServerAsync(token) is { } server)
                {
                    ShowFound(server, previousAddress);
                    return;
                }
                token.ThrowIfCancellationRequested();
                if (serverOnly)
                {
                    ShowUncertainStart();
                    return;
                }
                virtualBox = HomeAssistantSetup.VirtualBoxExecutable();
                var (machine, multiple) = virtualBox is null ? (null, false) : await HomeAssistantSetup.FindVirtualMachineAsync(virtualBox, token);
                if (multiple)
                {
                    status.Text = "Home Assistant 가상 머신이 여러 대 등록돼 있습니다. VirtualBox에서 사용할 가상 머신을 켜거나 서버 주소를 입력하세요.";
                }
                else if (machine?.CanStart == true)
                {
                    status.Text = $"‘{machine.Name}’ 가상 머신이 멈춰 있습니다.";
                    AddAction("가상 머신 켜기", () => Start(machine));
                }
                else if (machine is not null)
                {
                    status.Text = "Home Assistant 가상 머신은 등록돼 있지만 서버가 응답하지 않습니다. 켜져 있다면 잠시 뒤 다시 찾거나 브라우저에서 열린 주소를 입력하세요.";
                }
                else
                {
                    status.Text = "실행 중인 Home Assistant를 찾지 못했습니다.";
                    AddAction("이 PC에 설치", () => ShowWindowsSetup(window, virtualBox is not null, () => Check()));
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception ex) when (HomeAssistantSetup.IsSetupError(ex))
            {
                status.Text = "가상 머신을 확인할 수 없습니다. VirtualBox를 열어 상태를 확인하세요.";
                if (serverOnly)
                {
                    ShowUncertainStart();
                    return;
                }
                AddAction("Windows 설치 안내", () => ShowWindowsSetup(window, virtualBox is not null, () => Check()));
            }
            AddAction("다시 찾기", () => Check());
        }

        async void Start(HomeAssistantVirtualMachine machine)
        {
            actions.IsEnabled = false;
            status.Text = "가상 머신을 시작하는 중…";
            var previousAddress = address.Text;
            try
            {
                try { await HomeAssistantSetup.StartAsync(machine, token); }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    var state = await HomeAssistantSetup.ReadStateAsync(machine.Executable, machine.Id, token);
                    if (state is not ("running" or "starting" or "restoring"))
                    {
                        ShowUncertainStart();
                        return;
                    }
                }
                status.Text = "Home Assistant가 준비되기를 기다리는 중…";
                var readyBy = DateTime.UtcNow.AddMinutes(2);
                do
                {
                    if (await HomeAssistantSetup.FindServerAsync(token) is { } server)
                    {
                        ShowFound(server, previousAddress);
                        return;
                    }
                    await Task.Delay(TimeSpan.FromSeconds(2), token);
                } while (DateTime.UtcNow < readyBy);
                status.Text = "가상 머신을 켰습니다. Home Assistant가 열리면 다시 찾거나 브라우저에서 열린 주소를 입력하세요.";
                actions.Children.Clear();
                AddAction("다시 찾기", () => Check());
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex) when (HomeAssistantSetup.IsSetupError(ex))
            {
                ShowUncertainStart();
            }
            finally { actions.IsEnabled = true; }
        }

        void ShowUncertainStart()
        {
            status.Text = "가상 머신 시작 결과를 확인하지 못했습니다. VirtualBox에서 상태를 확인하거나 서버 주소를 입력하세요.";
            actions.Children.Clear();
            AddAction("서버 다시 찾기", () => Check(serverOnly: true));
        }

        void ShowFound(Uri server, string previousAddress)
        {
            var local = server == HomeAssistantSetup.LocalAddress;
            if (address.Text == previousAddress && (string.IsNullOrWhiteSpace(previousAddress) ||
                previousAddress == HomeAssistantSetup.LocalAddress.AbsoluteUri))
                address.Text = local ? server.AbsoluteUri : "";
            status.Text = local ? "이 PC에서 Home Assistant를 찾았습니다. 토큰을 발급해 연결하세요."
                : "네트워크에서 Home Assistant 응답을 찾았습니다. 연결할 서버의 HTTPS 주소를 입력하세요.";
            actions.Children.Clear();
        }

        void AddAction(string text, Action click)
        {
            var button = CalendarDialogs.DialogButton(text, click);
            button.Margin = new Thickness(0, 6, 6, 0);
            actions.Children.Add(button);
        }
    }

    private static void ShowWindowsSetup(Window owner, bool hasVirtualBox, Action check)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("이 PC에 Home Assistant 설치", form, 470, owner);
        if (!hasVirtualBox) AddStep("VirtualBox의 Windows 설치 프로그램을 받아 설치하세요.", "VirtualBox 받기", HomeAssistantSetup.VirtualBoxDownloads);
        AddStep("Home Assistant OS 이미지를 받아 가상 머신을 만들고 시작하세요.", "Windows 설치 안내", HomeAssistantSetup.WindowsGuide);
        form.Children.Add(Label("브라우저에서 Home Assistant를 열어 계정을 만든 뒤 돌아오세요.", true));
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "설치 후 다시 찾기", () => window.DialogResult = true);
        if (window.ShowDialog() == true) check();

        void AddStep(string text, string label, Uri page)
        {
            var button = CalendarDialogs.DialogButton(label, () => { if (TryOpenSetupPage(page, error)) error.Text = ""; });
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.Margin = new Thickness(0, 6, 0, 0);
            var step = new StackPanel { Children = { Label(text, true), button } };
            var card = TileSurface(step);
            card.Margin = new Thickness(0, 0, 0, 8);
            form.Children.Add(card);
        }
    }
}
