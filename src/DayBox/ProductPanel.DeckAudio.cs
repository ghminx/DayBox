using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private readonly DispatcherTimer deckAudioTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool readingDeckAudio;
    private bool updatingAudioSelection;
    private bool settingAudio;

    private void InitializeDeckAudio()
    {
        deckAudioTimer.Tick += async (_, _) => await RefreshDeckAudio();
        Loaded += (_, _) => UpdateDeckAudio();
        Unloaded += (_, _) => deckAudioTimer.Stop();
        DeckAudioCard.SizeChanged += (_, args) => ArrangeAudioFields(args.NewSize.Width);
    }

    private void UpdateDeckAudio()
    {
        var enabled = IsLoaded && panelVisible && HomePage.Visibility == Visibility.Visible &&
            DeckAudioCard.Parent == HomeCards && widgetDraft is null && !editingLayout;
        if (deckAudioTimer.IsEnabled == enabled) return;
        deckAudioTimer.IsEnabled = enabled;
        if (enabled) _ = RefreshDeckAudio();
    }

    private async Task RefreshDeckAudio()
    {
        if (!deckAudioTimer.IsEnabled || readingDeckAudio || settingAudio || AudioMenuOpen()) return;
        readingDeckAudio = true;
        try
        {
            var (output, input) = await Task.Run(DeckRunner.ReadAudioDevices);
            if (!deckAudioTimer.IsEnabled || settingAudio || AudioMenuOpen()) return;
            SetAudioChoices(DeckAudioOutput, output);
            SetAudioChoices(DeckAudioInput, input);
        }
        catch (InvalidOperationException) when (deckAudioTimer.IsEnabled)
        {
            SetAudioChoices(DeckAudioOutput, new DeckRunner.AudioDevices([new("", "조회 불가")], ""));
            SetAudioChoices(DeckAudioInput, new DeckRunner.AudioDevices([new("", "조회 불가")], ""));
        }
        catch (InvalidOperationException) { }
        finally { readingDeckAudio = false; }
    }

    private bool AudioMenuOpen() => DeckAudioOutput.IsDropDownOpen || DeckAudioInput.IsDropDownOpen;

    private void ArrangeAudioFields(double width)
    {
        var stacked = width < WidgetGrid.AudioSideBySideWidth;
        Grid.SetRow(AudioInputField, stacked ? 1 : 0);
        Grid.SetColumn(AudioInputField, stacked ? 0 : 2);
        Grid.SetColumnSpan(AudioInputField, stacked ? 3 : 1);
        Grid.SetColumnSpan((UIElement)AudioLayout.Children[0], stacked ? 3 : 1);
        AudioInputField.Margin = new Thickness(0, stacked ? 4 : 0, 0, 0);
    }

    private void SetAudioChoices(ComboBox picker, DeckRunner.AudioDevices snapshot)
    {
        updatingAudioSelection = true;
        try
        {
            var choices = snapshot.Devices;
            if (choices.Length == 0) choices = [new("", "장치 없음")];
            else if (snapshot.DefaultId is null) choices = [new("", "기본 장치 미지정"), .. choices];
            if (picker.ItemsSource is not DeckRunner.AudioDevice[] current || !current.SequenceEqual(choices))
                picker.ItemsSource = choices;
            picker.SelectedValue = snapshot.DefaultId ?? "";
            picker.IsEnabled = choices.Any(device => device.Id.Length > 0);
        }
        finally { updatingAudioSelection = false; }
    }

    private async void DeckAudioDevice_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (updatingAudioSelection || settingAudio || sender is not ComboBox { SelectedValue: string { Length: > 0 } id } picker)
            return;

        settingAudio = true;
        DeckAudioOutput.IsEnabled = DeckAudioInput.IsEnabled = false;
        try
        {
            var input = picker == DeckAudioInput;
            await Task.Run(() => DeckRunner.SetDefaultAudioDevice(input, id));
            AudioWidgetNotice.Text = "";
        }
        catch (InvalidOperationException ex) { AudioWidgetNotice.Text = ex.Message; }
        finally { settingAudio = false; }
        await RefreshDeckAudio();
    }
}
