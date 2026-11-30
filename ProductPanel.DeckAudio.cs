using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private readonly DispatcherTimer deckAudioTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool readingDeckAudio;

    private void InitializeDeckAudio()
    {
        deckAudioTimer.Tick += async (_, _) => await RefreshDeckAudio();
        Loaded += (_, _) => UpdateDeckAudio();
        Unloaded += (_, _) => deckAudioTimer.Stop();
    }

    private void UpdateDeckAudio()
    {
        var enabled = IsLoaded && panelVisible && DeckPage.Visibility == Visibility.Visible && !manageDeck;
        if (deckAudioTimer.IsEnabled == enabled) return;
        deckAudioTimer.IsEnabled = enabled;
        if (enabled) _ = RefreshDeckAudio();
    }

    private async Task RefreshDeckAudio()
    {
        if (!deckAudioTimer.IsEnabled || readingDeckAudio) return;
        readingDeckAudio = true;
        try
        {
            var (output, input) = await Task.Run(DeckRunner.ReadDefaultAudioDevices);
            if (!deckAudioTimer.IsEnabled) return;
            DeckAudioOutput.Text = $"기본 출력 · {output}";
            DeckAudioInput.Text = $"기본 입력 · {input}";
        }
        finally { readingDeckAudio = false; }
    }

    private void OpenSoundSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true });
            DeckNotice.Text = "";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        { DeckNotice.Text = "Windows 소리 설정을 열지 못했습니다."; }
    }
}
