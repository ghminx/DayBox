using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace DayBox;

internal sealed class MediaWidget : Border
{
    private const string Play = "M8 5l12 7-12 7z";
    private const string Pause = "M9 5v14 M15 5v14";
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly StackPanel links = new();
    private readonly UniformGrid shortcuts = new();
    private readonly StackPanel player = new();
    private readonly Grid track = new();
    private readonly StackPanel controls = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly TextBlock title = new() { FontSize = 18, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock artist = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock status = new() { FontSize = 11 };
    private readonly TextBlock error = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly Image art = new() { Width = 54, Height = 54, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 9, 0) };
    private readonly ProgressBar time = new() { Height = 5, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 7, 0, 0) };
    private readonly TextBlock elapsed = new() { FontSize = 11 };
    private readonly Button previous, toggle, next;
    private readonly bool preview;
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? session;
    private (string App, string Title, string Artist, string Album)? artKey;
    private bool reading, controlling, previewPlaying;
    private int previewTrack;
    internal event Action? ContentChanged;

    internal MediaWidget(bool preview = false)
    {
        this.preview = preview;
        SetResourceReference(StyleProperty, "PanelCard");
        Padding = new Thickness(10);
        AutomationProperties.SetAutomationId(this, "HomeWidgetMedia");
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Child = content;
        links.Children.Add(shortcuts);
        AddLink("YouTube 열기", "https://www.youtube.com/", Play);
        AddLink("YouTube Music 열기", "https://music.youtube.com/", DayBoxIcons.Headphones);
        content.Children.Add(links);
        var info = new DockPanel();
        DockPanel.SetDock(art, Dock.Left);
        info.Children.Add(art);
        var details = new StackPanel();
        status.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
        artist.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        details.Children.Add(status); details.Children.Add(title); details.Children.Add(artist);
        info.Children.Add(details);
        track.ColumnDefinitions.Add(new ColumnDefinition());
        track.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        track.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        track.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        track.Children.Add(info);
        track.Children.Add(controls);
        player.Children.Add(track);
        previous = AddControl("이전 곡", "M17 5l-9 7 9 7z M5 5v14", -1);
        toggle = AddControl("재생", Play, 0);
        toggle.SetResourceReference(StyleProperty, "PrimaryButton");
        next = AddControl("다음 곡", "M7 5l9 7-9 7z M19 5v14", 1);
        player.Children.Add(time); player.Children.Add(elapsed);
        content.Children.Add(player);
        error.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
        content.Children.Add(error);
        SizeChanged += (_, args) => Fit(args.NewSize.Width, args.NewSize.Height);
        timer.Tick += async (_, _) => await Refresh();
        Unloaded += (_, _) => SetActive(false);
        if (preview) ShowSample();
        else ShowEmpty();

        void AddLink(string label, string url, string icon)
        {
            var button = new Button { MinHeight = 32, Padding = new Thickness(5, 3, 5, 3) };
            DayBoxIcons.SetButtonLabel(button, label, icon);
            if (button.Content is StackPanel stack && stack.Children[1] is TextBlock copy) copy.TextWrapping = TextWrapping.Wrap;
            button.Click += (_, _) => { if (!preview) try { DeckRunner.Open(DeckAction.Url, url); } catch (InvalidOperationException ex) { ShowError(ex.Message); } };
            shortcuts.Children.Add(button);
        }
        Button AddControl(string label, string icon, int command)
        {
            var button = new Button { MinWidth = 28, MinHeight = 28, Padding = new Thickness(3, 2, 3, 2) };
            button.Content = DayBoxIcons.Draw(icon, 15);
            AutomationProperties.SetName(button, label);
            button.ToolTip = label;
            button.Click += async (_, _) => await Control(command);
            controls.Children.Add(button);
            return button;
        }
    }

    internal void SetActive(bool active)
    {
        if (preview || timer.IsEnabled == active) return;
        timer.IsEnabled = active;
        if (active) _ = Refresh();
        else session = null;
    }

    internal void MeasureForWidth(double width) => Fit(width, 200);

    internal void SetPreviewState(bool? playing)
    {
        if (playing is null) { ShowEmpty(); return; }
        previewPlaying = playing.Value;
        ShowSample();
    }

    private void ShowEmpty()
    {
        var changed = player.Visibility == Visibility.Visible;
        links.Visibility = Visibility.Visible; player.Visibility = Visibility.Collapsed;
        if (changed) ContentChanged?.Invoke();
    }

    private void ShowSample()
    {
        var (song, performer, duration, color) = previewTrack switch
        {
            1 => ("푸른 창", "여울", 192, Color.FromRgb(57, 121, 154)),
            2 => ("느린 파도", "해온", 247, Color.FromRgb(135, 91, 139)),
            _ => ("새벽선", "윤슬", 216, Color.FromRgb(119, 100, 167))
        };
        var cover = new DrawingGroup();
        using (var drawing = cover.Open())
        {
            drawing.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(54, 36, 82), color, 145), null, new Rect(0, 0, 54, 54), 9, 9);
            drawing.DrawEllipse(Brushes.Lavender, null, new Point(38, 14), 4, 4);
            for (var radius = 12; radius <= 30; radius += 6)
                drawing.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 215, 239, 234)), 1), new Point(29, 48), radius, radius / 3d);
        }
        art.Source = new DrawingImage(cover);
        ShowPlaying(song, performer, previewPlaying, 84, duration);
    }

    private void ShowPlaying(string song, string performer, bool playing, double position, double duration)
    {
        var changed = player.Visibility != Visibility.Visible || title.Text != song || artist.Text != performer;
        links.Visibility = Visibility.Collapsed; player.Visibility = Visibility.Visible;
        title.Text = song; title.ToolTip = song; artist.Text = performer;
        status.Text = playing ? "재생 중" : "일시정지";
        status.SetResourceReference(TextBlock.ForegroundProperty, playing ? "SuccessBrush" : "MutedBrush");
        var label = playing ? "일시정지" : "재생";
        AutomationProperties.SetName(toggle, label); toggle.ToolTip = label;
        toggle.Content = DayBoxIcons.Draw(playing ? Pause : Play, 15);
        time.Maximum = Math.Max(1, duration); time.Value = Math.Clamp(position, 0, time.Maximum);
        elapsed.Text = duration > 0 ? $"{TimeSpan.FromSeconds(time.Value):m\\:ss} / {TimeSpan.FromSeconds(duration):m\\:ss}" : "";
        Fit(ActualWidth, ActualHeight);
        if (changed) ContentChanged?.Invoke();
    }

    private void Fit(double width, double height)
    {
        shortcuts.Rows = width < 274 ? 2 : 1;
        shortcuts.Columns = 3 - shortcuts.Rows;
        var compact = width < 232;
        Grid.SetColumn(controls, compact ? 0 : 1);
        Grid.SetRow(controls, compact ? 1 : 0);
        controls.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        artist.Visibility = width >= 232 && height >= 120 ? Visibility.Visible : Visibility.Collapsed;
        art.Visibility = width >= 274 && height >= 145 && art.Source is not null ? Visibility.Visible : Visibility.Collapsed;
        time.Visibility = elapsed.Visibility = width >= 274 && height >= 145 && elapsed.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task Refresh()
    {
        if (reading || controlling || !timer.IsEnabled) return;
        reading = true;
        try
        {
            manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var current = manager.GetCurrentSession();
            var playback = current?.GetPlaybackInfo();
            var state = playback?.PlaybackStatus;
            if (!timer.IsEnabled) return;
            if (current is null || state is not (GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused))
            { session = null; ShowEmpty(); return; }
            var item = await current.TryGetMediaPropertiesAsync();
            if (!timer.IsEnabled || controlling) return;
            if (string.IsNullOrWhiteSpace(item?.Title)) { session = null; ShowEmpty(); return; }
            var key = (current.SourceAppUserModelId, item.Title, item.Artist, item.AlbumTitle);
            if (artKey != key)
            {
                artKey = key; art.Source = null;
                if (item.Thumbnail is { } thumbnail)
                {
                    try
                    {
                        using var stream = await thumbnail.OpenReadAsync();
                        if (stream.Size is > 0 and <= 8_388_608)
                        {
                            using var reader = new DataReader(stream);
                            var loaded = await reader.LoadAsync((uint)stream.Size);
                            if (loaded == stream.Size)
                            {
                                var bytes = new byte[loaded];
                                reader.ReadBytes(bytes);
                                using var buffer = new MemoryStream(bytes);
                                var bitmap = new BitmapImage();
                                bitmap.BeginInit();
                                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                                bitmap.DecodePixelWidth = 128;
                                bitmap.StreamSource = buffer;
                                bitmap.EndInit();
                                art.Source = bitmap;
                            }
                        }
                    }
                    catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException or FormatException or NotSupportedException)
                    { art.Source = null; }
                }
            }
            if (!timer.IsEnabled || controlling) return;
            session = current;
            previous.IsEnabled = playback?.Controls?.IsPreviousEnabled == true;
            next.IsEnabled = playback?.Controls?.IsNextEnabled == true;
            var timeline = current.GetTimelineProperties();
            ShowPlaying(item.Title, item.Artist, state == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                (timeline.Position-timeline.StartTime).TotalSeconds, (timeline.EndTime-timeline.StartTime).TotalSeconds);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException or NotSupportedException)
        { if (timer.IsEnabled) { session = null; ShowEmpty(); ShowError("Windows 미디어 정보를 읽을 수 없습니다."); } }
        finally { reading = false; }
    }

    private async Task Control(int command)
    {
        if (preview) { if (command == 0) previewPlaying = !previewPlaying; else previewTrack = (previewTrack + command + 3) % 3; ShowSample(); return; }
        if (controlling || session is not { } current) return;
        controlling = true;
        try
        {
            var changed = command switch { -1 => await current.TrySkipPreviousAsync(), 1 => await current.TrySkipNextAsync(),
                _ => await DeckRunner.ToggleMediaSession(current) };
            ShowError(changed ? "" : "현재 플레이어에서 이 동작을 사용할 수 없습니다.");
        }
        catch (COMException) { ShowError("미디어 세션에 연결할 수 없습니다."); }
        finally { controlling = false; }
        await Refresh();
    }

    private void ShowError(string message)
    {
        error.Text = message; error.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
