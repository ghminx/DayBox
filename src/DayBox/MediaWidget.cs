using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace DayBox;

internal sealed class MediaWidget : Border
{
    private enum Command { Previous, Toggle, Next, Seek }

    private const string Play = "M8 5l12 7-12 7z";
    private const string Pause = "M9 5v14 M15 5v14";
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer emptyDelay = new() { Interval = TimeSpan.FromSeconds(4) };
    private readonly StackPanel links = new();
    private readonly UniformGrid shortcuts = new();
    private readonly StackPanel player = new();
    private readonly Grid track = new(), presentation = new();
    private readonly Border tint = new() { IsHitTestVisible = false, Margin = new Thickness(-10), CornerRadius = new CornerRadius(12), Visibility = Visibility.Collapsed };
    private readonly StackPanel controls = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly TextBlock title = new() { FontSize = 18, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock artist = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock status = new() { FontSize = 11 };
    private readonly TextBlock error = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly Image art = new() { Width = 54, Height = 54, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 9, 0) };
    private readonly Grid positionBar = new();
    private readonly ProgressBar time = new() { Height = 5, Minimum = 0, Maximum = 1, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock elapsed = new() { FontSize = 11 };
    private readonly Slider seek = new() { MinHeight = 24, SmallChange = 5, LargeChange = 15 };
    private readonly Button retry;
    private readonly Button previous, toggle, next;
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? session;
    private (string App, string Title, string Artist, string Album)? trackKey;
    private bool active, trackReady, controlling, dragging, updatingSeek, automaticHeight;
    private int activation, trackRevision;
    private MediaProgress progress = new();
    internal event Action? ContentChanged;

    internal MediaWidget()
    {
        SetResourceReference(StyleProperty, "PanelCard");
        Padding = new Thickness(10);
        AutomationProperties.SetAutomationId(this, "HomeWidgetMedia");
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var surface = new Grid();
        surface.Children.Add(tint);
        surface.Children.Add(content);
        Child = surface;
        links.Children.Add(shortcuts);
        AddLink("YouTube 열기", "https://www.youtube.com/", Play);
        AddLink("YouTube Music 열기", "https://music.youtube.com/", DayBoxIcons.Headphones);
        content.Children.Add(links);
        var info = new DockPanel();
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
        presentation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        presentation.ColumnDefinitions.Add(new ColumnDefinition());
        presentation.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        presentation.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        presentation.Children.Add(art);
        presentation.Children.Add(track);
        player.Children.Add(presentation);
        previous = AddControl("이전 곡", "M17 5l-9 7 9 7z M5 5v14", Command.Previous);
        toggle = AddControl("재생", Play, Command.Toggle);
        toggle.SetResourceReference(StyleProperty, "PrimaryButton");
        next = AddControl("다음 곡", "M7 5l9 7-9 7z M19 5v14", Command.Next);
        positionBar.Height = seek.MinHeight;
        positionBar.Children.Add(time);
        positionBar.Children.Add(seek);
        player.Children.Add(positionBar);
        player.Children.Add(elapsed);
        content.Children.Add(player);
        error.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
        content.Children.Add(error);
        SizeChanged += (_, args) => Fit(args.NewSize.Width, args.NewSize.Height);
        retry = CalendarDialogs.DialogButton("다시 연결", async () =>
        {
            retry!.Visibility = Visibility.Collapsed;
            await ConnectAsync();
        });
        retry.Visibility = Visibility.Collapsed;
        retry.HorizontalAlignment = HorizontalAlignment.Left;
        content.Children.Add(retry);
        AutomationProperties.SetName(seek, "재생 위치");
        AutomationProperties.SetName(time, "재생 진행 상태");
        seek.PreviewMouseLeftButtonDown += (_, args) =>
        {
            if (controlling || !trackReady || !progress.CanSeek) return;
            args.Handled = true;
            seek.Focus();
            dragging = seek.CaptureMouse();
            if (dragging) SeekMove(args);
        };
        seek.PreviewMouseMove += (_, args) => { if (dragging) SeekMove(args); };
        seek.PreviewMouseLeftButtonUp += async (_, args) =>
        {
            if (!dragging) return;
            args.Handled = true;
            SeekMove(args);
            var target = seek.Value;
            dragging = false;
            seek.ReleaseMouseCapture();
            await ControlAsync(Command.Seek, target);
        };
        seek.LostMouseCapture += (_, _) => CancelSeek();
        seek.ValueChanged += async (_, args) =>
        {
            if (updatingSeek) return;
            UpdatePositionLabel(args.NewValue);
            if (!dragging) await ControlAsync(Command.Seek, args.NewValue);
        };
        timer.Tick += (_, _) => RenderPosition();
        emptyDelay.Tick += (_, _) =>
        {
            emptyDelay.Stop();
            BindCurrent(allowGrace: false);
        };
        Unloaded += (_, _) => SetActive(false);
        ShowEmpty();

        void AddLink(string label, string url, string icon)
        {
            var button = new Button { MinHeight = 32, Padding = new Thickness(5, 3, 5, 3) };
            DayBoxIcons.SetButtonLabel(button, label, icon);
            if (button.Content is StackPanel stack && stack.Children[1] is TextBlock copy) copy.TextWrapping = TextWrapping.Wrap;
            button.Click += (_, _) => { try { DeckRunner.Open(DeckAction.Url, url); } catch (InvalidOperationException ex) { ShowError(ex.Message); } };
            shortcuts.Children.Add(button);
        }
        Button AddControl(string label, string icon, Command command)
        {
            var button = new Button { Width = 32, Height = 32, MinHeight = 32, Padding = new Thickness(0) };
            button.Content = DayBoxIcons.Draw(icon, 15);
            AutomationProperties.SetName(button, label);
            button.ToolTip = label;
            button.Click += async (_, _) => await ControlAsync(command);
            controls.Children.Add(button);
            return button;
        }
    }

    internal void SetActive(bool value)
    {
        if (active == value) return;
        active = value;
        activation++;
        if (value) _ = ConnectAsync();
        else
        {
            timer.Stop();
            emptyDelay.Stop();
            CancelSeek();
            Unbind();
            if (manager is { } connected) connected.CurrentSessionChanged -= SessionChanged;
            manager = null;
        }
    }

    internal void MeasureForWidth(double width) => Fit(width, 200);

    internal void ApplySize(double width, double height, bool automatic)
    {
        automaticHeight = automatic;
        Fit(width, height);
    }

    private async Task ConnectAsync()
    {
        var generation = activation;
        try
        {
            var connected = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (!active || generation != activation) return;
            manager = connected;
            connected.CurrentSessionChanged += SessionChanged;
            retry.Visibility = Visibility.Collapsed;
            ShowError("");
            BindCurrent();
        }
        catch (Exception ex) when (IsMediaFailure(ex))
        {
            if (!active || generation != activation) return;
            retry.Visibility = Visibility.Visible;
            ShowEmpty();
            ShowError("Windows 미디어에 연결할 수 없습니다.");
        }
    }

    private void SessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs _) =>
        Post(() => { if (active && ReferenceEquals(manager, sender)) BindCurrent(); });

    private void BindCurrent(bool allowGrace = true)
    {
        try
        {
            var current = manager?.GetCurrentSession();
            if (ReferenceEquals(session, current))
            {
                if (current is null) ShowEmptyAfterTransition(allowGrace);
                else if (!allowGrace) _ = ReadTrackAsync(current, allowGrace: false);
                return;
            }
            Unbind();
            ShowError("");
            timer.Stop();
            if (current is null)
            {
                ShowEmptyAfterTransition(allowGrace);
                return;
            }
            session = current;
            current.MediaPropertiesChanged += TrackChanged;
            current.PlaybackInfoChanged += PlaybackChanged;
            current.TimelinePropertiesChanged += TimelineChanged;
            _ = ReadTrackAsync(current);
        }
        catch (Exception ex) when (IsMediaFailure(ex))
        {
            ShowEmptyAfterTransition(allowGrace);
            if (!emptyDelay.IsEnabled) ShowError("Windows 재생 세션을 읽을 수 없습니다.");
        }
    }

    private void Unbind()
    {
        trackRevision++;
        trackReady = false;
        if (session is not { } current) return;
        current.MediaPropertiesChanged -= TrackChanged;
        current.PlaybackInfoChanged -= PlaybackChanged;
        current.TimelinePropertiesChanged -= TimelineChanged;
        session = null;
    }

    private void TrackChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) =>
        Post(() => { if (IsCurrent(sender)) _ = ReadTrackAsync(sender); });

    private void PlaybackChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) =>
        Post(() =>
        {
            if (!IsCurrent(sender)) return;
            if (trackReady) UpdatePlayback(sender);
            else _ = ReadTrackAsync(sender);
        });

    private void TimelineChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs _) =>
        Post(() => { if (IsCurrent(sender)) UpdatePlayback(sender); });

    private void Post(Action action)
    {
        if (!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(action, DispatcherPriority.Normal);
    }

    private bool IsCurrent(GlobalSystemMediaTransportControlsSession current) => active && ReferenceEquals(session, current);

    private async Task ReadTrackAsync(GlobalSystemMediaTransportControlsSession current, bool allowGrace = true)
    {
        var revision = ++trackRevision;
        var trackRendered = false;
        try
        {
            var item = await current.TryGetMediaPropertiesAsync();
            if (!IsCurrent(current) || revision != trackRevision) return;
            var playback = current.GetPlaybackInfo();
            if (string.IsNullOrWhiteSpace(item?.Title) || !CanShowTrack(playback))
            {
                ShowEmptyAfterTransition(allowGrace);
                return;
            }

            var key = (current.SourceAppUserModelId, item.Title, item.Artist, item.AlbumTitle);
            var changed = trackKey != key;
            if (changed)
            {
                trackKey = key;
                art.Source = null;
                tint.Background = null;
                CancelSeek();
                progress = new MediaProgress();
            }
            title.Text = item.Title;
            title.ToolTip = item.Title;
            artist.Text = item.Artist;
            if (!trackReady) ShowError("");
            trackReady = true;
            RenderPlayback(current, playback);
            trackRendered = true;
            if (changed) ContentChanged?.Invoke();

            // 브라우저가 같은 곡에 앱 아이콘을 먼저 전달한 뒤 표지를 보내는 경우 반영
            if (item.Thumbnail is not { } thumbnail) return;
            var bitmap = await ReadArtAsync(thumbnail);
            if (!IsCurrent(current) || revision != trackRevision || bitmap is null) return;
            var pixel = new byte[4];
            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            converted.CopyPixels(new Int32Rect(bitmap.PixelWidth / 2, bitmap.PixelHeight / 2, 1, 1), pixel, 4, 0);
            art.Source = bitmap;
            tint.Background = new LinearGradientBrush(Color.FromArgb(46, pixel[2], pixel[1], pixel[0]), Colors.Transparent, 90);
            Fit(ActualWidth, ActualHeight);
            ContentChanged?.Invoke();
        }
        catch (Exception ex) when (IsMediaFailure(ex))
        {
            if (!IsCurrent(current) || revision != trackRevision || trackRendered) return;
            ShowEmptyAfterTransition(allowGrace);
            if (!emptyDelay.IsEnabled) ShowError("곡 정보를 읽을 수 없습니다.");
        }
    }

    private static async Task<BitmapImage?> ReadArtAsync(IRandomAccessStreamReference thumbnail)
    {
        using var stream = await thumbnail.OpenReadAsync();
        if (stream.Size is 0 or > 8_388_608) return null;
        using var reader = new DataReader(stream);
        var loaded = await reader.LoadAsync((uint)stream.Size);
        if (loaded != stream.Size) return null;
        var bytes = new byte[loaded];
        reader.ReadBytes(bytes);
        using var buffer = new MemoryStream(bytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = 220;
        bitmap.StreamSource = buffer;
        bitmap.EndInit();
        return bitmap;
    }

    private void ShowEmpty()
    {
        var changed = player.Visibility == Visibility.Visible;
        emptyDelay.Stop();
        timer.Stop();
        CancelSeek();
        trackReady = false;
        trackKey = null;
        art.Source = null;
        tint.Background = null;
        progress = new MediaProgress();
        links.Visibility = Visibility.Visible;
        player.Visibility = Visibility.Collapsed;
        tint.Visibility = Visibility.Collapsed;
        if (changed) ContentChanged?.Invoke();
    }

    private void ShowEmptyAfterTransition(bool allowGrace)
    {
        if (!allowGrace || player.Visibility != Visibility.Visible)
        {
            ShowEmpty();
            return;
        }
        trackReady = false;
        timer.Stop();
        CancelSeek();
        previous.IsEnabled = toggle.IsEnabled = next.IsEnabled = false;
        Fit(ActualWidth, ActualHeight);
        // 곡이 바뀌는 동안 Windows에서 일시적으로 비어 있는 세션이나 재생 상태를 반환함
        if (!emptyDelay.IsEnabled) emptyDelay.Start();
    }

    private static bool CanShowTrack([NotNullWhen(true)] GlobalSystemMediaTransportControlsSessionPlaybackInfo? playback) =>
        playback?.PlaybackStatus is GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;

    private void UpdatePlayback(GlobalSystemMediaTransportControlsSession current)
    {
        if (!trackReady) return;
        try
        {
            var playback = current.GetPlaybackInfo();
            if (!CanShowTrack(playback))
            {
                ShowEmptyAfterTransition(allowGrace: true);
                return;
            }
            RenderPlayback(current, playback);
        }
        catch (Exception ex) when (IsMediaFailure(ex))
        {
            ShowEmptyAfterTransition(allowGrace: true);
            if (!emptyDelay.IsEnabled) ShowError("재생 상태를 읽을 수 없습니다.");
        }
    }

    private void RenderPlayback(GlobalSystemMediaTransportControlsSession current, GlobalSystemMediaTransportControlsSessionPlaybackInfo playback)
    {
        var playing = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var capabilities = playback.Controls;
        var timeline = current.GetTimelineProperties();
        var rate = playback.PlaybackRate ?? 1;
        progress.Update(new MediaTimeline(timeline.StartTime.TotalSeconds, timeline.EndTime.TotalSeconds,
            timeline.MinSeekTime.TotalSeconds, timeline.MaxSeekTime.TotalSeconds, timeline.Position.TotalSeconds, timeline.LastUpdatedTime),
            playing, double.IsFinite(rate) && rate >= 0 ? rate : 1, capabilities?.IsPlaybackPositionEnabled == true, DateTimeOffset.UtcNow);

        emptyDelay.Stop();
        var changed = player.Visibility != Visibility.Visible;
        player.Visibility = Visibility.Visible;
        links.Visibility = Visibility.Collapsed;
        previous.IsEnabled = capabilities?.IsPreviousEnabled == true;
        toggle.IsEnabled = playing ? capabilities?.IsPauseEnabled == true : capabilities?.IsPlayEnabled == true;
        next.IsEnabled = capabilities?.IsNextEnabled == true;
        status.Text = playing ? "재생 중" : "일시정지";
        status.SetResourceReference(TextBlock.ForegroundProperty, playing ? "SuccessBrush" : "MutedBrush");
        var label = playing ? "일시정지" : "재생";
        if (!Equals(toggle.ToolTip, label))
        {
            AutomationProperties.SetName(toggle, label);
            toggle.ToolTip = label;
            toggle.Content = DayBoxIcons.Draw(playing ? Pause : Play, 15);
        }
        if (dragging && !progress.CanSeek) CancelSeek();
        timer.IsEnabled = playing && progress.Duration > 0;
        RenderPosition();
        Fit(ActualWidth, ActualHeight);
        if (changed) ContentChanged?.Invoke();
    }

    private void RenderPosition()
    {
        if (dragging) return;
        updatingSeek = true;
        try
        {
            var position = progress.Current(DateTimeOffset.UtcNow);
            time.Maximum = seek.Maximum = Math.Max(1, progress.Duration);
            time.Value = seek.Value = position;
            UpdatePositionLabel(position);
        }
        finally { updatingSeek = false; }
    }

    private void UpdatePositionLabel(double position)
    {
        var current = FormatTime(position);
        elapsed.Text = progress.Duration > 0 ? $"{current} / {FormatTime(progress.Duration)}" : "";
        AutomationProperties.SetHelpText(seek, current);
    }

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{time.Minutes}:{time.Seconds:00}";
    }

    private void Fit(double width, double height)
    {
        shortcuts.Rows = width < 274 ? 2 : 1;
        shortcuts.Columns = 3 - shortcuts.Rows;
        var stacked = width < 232;
        var tall = !automaticHeight && width >= 304 && height >= 248;
        var showDetails = width >= 274 && (automaticHeight || height >= 126);
        var artwork = showDetails && art.Source is not null;
        Grid.SetColumn(controls, stacked ? 0 : 1);
        Grid.SetRow(controls, stacked ? 1 : 0);
        controls.HorizontalAlignment = stacked ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        Grid.SetColumn(track, tall ? 0 : 1);
        Grid.SetColumnSpan(track, tall ? 2 : 1);
        Grid.SetRow(track, tall ? 1 : 0);
        Grid.SetColumnSpan(art, tall ? 2 : 1);
        art.Width = art.Height = tall ? Math.Clamp(Math.Min(height - 144, width - 40), 96, 184) : 54;
        art.Margin = tall ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 9, 0);
        // 곡 정보가 순서대로 도착해도 표지와 진행 상태의 공간 유지
        art.Visibility = !showDetails ? Visibility.Collapsed : artwork ? Visibility.Visible : Visibility.Hidden;
        tint.Visibility = tall && artwork && player.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        artist.Visibility = width >= 232 && (automaticHeight || height >= 120) ? Visibility.Visible : Visibility.Collapsed;
        positionBar.Visibility = showDetails ? Visibility.Visible : Visibility.Collapsed;
        var timeline = progress.Duration > 0;
        var seekable = progress.CanSeek;
        seek.Visibility = seekable ? Visibility.Visible : Visibility.Collapsed;
        seek.IsEnabled = trackReady;
        time.Visibility = timeline && !seekable ? Visibility.Visible : Visibility.Collapsed;
        elapsed.Visibility = !showDetails ? Visibility.Collapsed : timeline ? Visibility.Visible : Visibility.Hidden;
        if (dragging && (!showDetails || !trackReady || !seekable)) CancelSeek();
    }

    private void SeekMove(MouseEventArgs args)
    {
        if (seek.Template.FindName("PART_Track", seek) is not Track trackPart) return;
        var x = args.GetPosition(trackPart).X;
        var halfThumb = (trackPart.Thumb?.ActualWidth ?? 0) / 2;
        var span = trackPart.ActualWidth - 2 * halfThumb;
        if (span > 0) seek.Value = seek.Maximum * Math.Clamp((x - halfThumb) / span, 0, 1);
    }

    private void CancelSeek()
    {
        if (!dragging) return;
        dragging = false;
        seek.ReleaseMouseCapture();
        RenderPosition();
    }

    private async Task ControlAsync(Command command, double? seekPosition = null)
    {
        if (controlling || !trackReady || session is not { } current)
        {
            RenderPosition();
            return;
        }
        var revision = trackRevision;
        controlling = true;
        try
        {
            if (!ReferenceEquals(manager?.GetCurrentSession(), current)) { BindCurrent(); return; }
            var target = seekPosition is { } seconds ? progress.SeekTarget(seconds) : null;
            var changed = command switch
            {
                Command.Previous => await current.TrySkipPreviousAsync(),
                Command.Next => await current.TrySkipNextAsync(),
                Command.Toggle => await DeckRunner.ToggleMediaSession(current),
                _ => target is { } position && current.GetPlaybackInfo()?.Controls?.IsPlaybackPositionEnabled == true &&
                    await current.TryChangePlaybackPositionAsync(position.Ticks)
            };
            if (!IsCurrent(current) || revision != trackRevision) return;
            if (changed && target is { } absolute) progress.AcceptSeek(absolute, DateTimeOffset.UtcNow);
            ShowError(changed ? "" : target is not null ? "플레이어가 재생 위치 변경을 거절했습니다." : "현재 플레이어에서 이 동작을 사용할 수 없습니다.");
            UpdatePlayback(current);
        }
        catch (Exception ex) when (IsMediaFailure(ex))
        {
            if (IsCurrent(current) && revision == trackRevision) ShowError("미디어 세션에 연결할 수 없습니다.");
        }
        finally
        {
            controlling = false;
            RenderPosition();
        }
    }

    private static bool IsMediaFailure(Exception ex) =>
        ex is COMException or UnauthorizedAccessException or IOException or FormatException or NotSupportedException or InvalidOperationException or ArgumentException;

    private void ShowError(string message)
    {
        var visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var changed = error.Visibility != visibility;
        error.Text = message;
        error.Visibility = visibility;
        if (changed) ContentChanged?.Invoke();
    }
}
