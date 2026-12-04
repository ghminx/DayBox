using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Windows.Devices.Geolocation;

namespace DayBox;

internal partial class ProductPanel
{
    private readonly DispatcherTimer weatherTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private Grid? weatherPanel;
    private WidgetSize weatherSize;
    private bool weatherShowHourly, weatherCompactDays, weatherCompactHours, weatherAllowed;
    private int weatherHourColumns = 6, weatherHourCount = 6;
    private CancellationTokenSource? weatherLoad;
    private WeatherForecast? forecast;
    private (double Latitude, double Longitude)? forecastLocation;
    private DateTimeOffset lastWeatherAttempt, lastWeatherSuccess;
    private string? weatherError;

    private void InitializeWeather()
    {
        weatherAllowed = File.Exists(store.WeatherLocationPreference);
        weatherTimer.Tick += (_, _) => UpdateWeatherSampling();
        Loaded += (_, _) => UpdateWeatherSampling();
        Unloaded += (_, _) => StopWeatherSampling();
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateWeatherSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopWeatherSampling();
    }

    private Border CreateWeatherCard(WidgetSize size)
    {
        var content = new Grid();
        var card = new Border { Child = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        card.SetResourceReference(StyleProperty, "PanelCard");
        card.Padding = new Thickness(10, 6, 10, 6);
        weatherPanel = content;
        weatherSize = size;
        weatherShowHourly = size == WidgetSize.Medium;
        weatherCompactDays = false;
        card.SizeChanged += (_, e) =>
        {
            if (content != weatherPanel) return;
            FitWeather(e.NewSize.Width, e.NewSize.Height, card.VerticalAlignment == VerticalAlignment.Top);
        };
        RenderWeather();
        return card;
    }

    private void FitWeather(double width, double height, bool automatic)
    {
        var columns = width >= 276 ? 6 : 3;
        var compact = width >= 350;
        var daily = compact ? automatic || height >= 204 : !automatic && width >= 205 && height >= 277;
        daily &= forecast?.Daily.Length != 0;
        var hourCount = !automatic && columns == 3 && height < 236 ? 3 : 6;
        var hourly = width >= 205 && (automatic || height >= (columns == 6 ? 152 : 178)) &&
            (!daily || !automatic && height >= (compact ? 258 : 392));
        var compactHours = hourly && !automatic && height < 185;
        var next = daily ? WidgetSize.Large : hourly ? WidgetSize.Medium : WidgetSize.Small;
        if (next == weatherSize && hourly == weatherShowHourly && compact == weatherCompactDays &&
            compactHours == weatherCompactHours && columns == weatherHourColumns && hourCount == weatherHourCount) return;
        weatherSize = next;
        weatherShowHourly = hourly;
        weatherCompactDays = compact;
        weatherCompactHours = compactHours;
        weatherHourColumns = columns;
        weatherHourCount = hourCount;
        RenderWeather();
    }

    private bool WeatherVisible => IsLoaded && panelVisible && HomePage.Visibility == Visibility.Visible &&
        widgetDraft is null && !editingLayout && settingsSection is null && weatherPanel is not null;

    private bool WeatherStale(DateTimeOffset now) => forecast is { } reading &&
        (now - lastWeatherSuccess >= WeatherForecast.RefreshAfter || reading.Today(now) != reading.Current.LocalTime.Date);

    private void UpdateWeatherSampling()
    {
        if (!WeatherVisible) { StopWeatherSampling(); return; }
        var now = DateTimeOffset.UtcNow;
        weatherTimer.IsEnabled = weatherAllowed;
        if (weatherAllowed && weatherLoad is null && now - lastWeatherAttempt >= TimeSpan.FromMinutes(2) &&
            (forecast is null || weatherError is not null || WeatherStale(now))) _ = RefreshWeather();
        else if (WeatherStale(now)) RenderWeather();
    }

    private void StopWeatherSampling()
    {
        weatherTimer.Stop();
        weatherLoad?.Cancel();
    }

    private void ChooseWeatherLocation()
    {
        if (weatherAllowed) { _ = RefreshWeather(); return; }
        var form = new StackPanel { Margin = new Thickness(18) };
        var (dialog, error) = CalendarDialogs.CreateWindow("현재 위치 사용", form, 410, null);
        form.Children.Add(new TextBlock
        {
            Text = "Windows에서 위치를 허용하면 주변 예보를 표시합니다. Open-Meteo에 소수점 두 자리로 줄인 좌표를 보냅니다.",
            TextWrapping = TextWrapping.Wrap
        });
        var settings = CalendarDialogs.DialogButton("Windows 위치 설정", () =>
        {
            try { using var process = Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { error.Text = "Windows 설정을 열 수 없습니다."; }
        });
        settings.HorizontalAlignment = HorizontalAlignment.Left;
        settings.Margin = new Thickness(0, 10, 0, 0);
        form.Children.Add(settings);
        form.Children.Add(error);
        Button allow = null!;
        var actions = CalendarDialogs.AddActions(form, dialog, "위치 사용", async () =>
        {
            allow.IsEnabled = false;
            try
            {
                if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed)
                {
                    error.Text = "Windows 위치 설정에서 위치 서비스 및 데스크톱 앱의 위치 액세스를 허용하세요.";
                    return;
                }
                if (!dialog.IsVisible) return;
                File.WriteAllText(store.WeatherLocationPreference, "1");
                weatherAllowed = true;
                weatherError = null;
                dialog.DialogResult = true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or COMException or InvalidOperationException or IOException)
            { error.Text = "위치 권한이나 이 PC의 저장 설정을 확인하세요."; }
            finally { allow.IsEnabled = true; }
        });
        allow = (Button)actions.Children[1];
        allow.IsDefault = false;
        if (dialog.ShowDialog() == true) UpdateWeatherSampling();
    }

    private async Task RefreshWeather()
    {
        if (!WeatherVisible || !weatherAllowed || weatherLoad is not null) return;
        using var request = new CancellationTokenSource();
        weatherLoad = request;
        lastWeatherAttempt = DateTimeOffset.UtcNow;
        RenderWeather();
        (double Latitude, double Longitude)? position = null;
        try
        {
            var locator = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
            var result = await locator.GetGeopositionAsync(TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(8)).AsTask(request.Token);
            if (locator.LocationStatus is PositionStatus.Disabled or PositionStatus.NotAvailable)
                throw new UnauthorizedAccessException();
            var point = result.Coordinate.Point.Position;
            position = (Math.Round(point.Latitude, 2), Math.Round(point.Longitude, 2));
            var fetched = await WeatherForecast.LoadAsync(position.Value.Latitude, position.Value.Longitude, request.Token);
            if (request.IsCancellationRequested) return;
            forecast = fetched;
            forecastLocation = position;
            lastWeatherSuccess = DateTimeOffset.UtcNow;
            weatherError = null;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { lastWeatherAttempt = default; }
        catch (Exception ex) when (ex is UnauthorizedAccessException || ex.HResult == unchecked((int)0x80070005))
        {
            forecast = null;
            weatherAllowed = false;
            weatherError = "Windows 위치 권한을 확인하세요.";
            try { File.Delete(store.WeatherLocationPreference); }
            catch (Exception fileError) when (fileError is IOException or UnauthorizedAccessException)
            { weatherError = "Windows 위치 권한 및 이 PC의 저장 설정을 확인하세요."; }
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            if (position != forecastLocation) forecast = null;
            weatherError = position.HasValue ? "날씨를 조회하지 못했습니다." : "현재 위치를 확인할 수 없습니다.";
        }
        finally
        {
            weatherLoad = null;
            if (WeatherVisible)
            {
                weatherTimer.IsEnabled = weatherAllowed;
                RenderWeather();
                QueueWidgetReflow();
            }
        }
    }

    private void RenderWeather()
    {
        if (weatherPanel is not { } panel) return;
        panel.Children.Clear();
        panel.RowDefinitions.Clear();
        var now = DateTimeOffset.UtcNow;
        var stale = WeatherStale(now) || weatherError is not null;
        var gap = weatherCompactHours ? 4 : 6;
        var title = new DockPanel();
        var command = weatherAllowed ? "날씨 새로고침" : "현재 위치 사용";
        var refresh = CommandButton("", command, ChooseWeatherLocation);
        refresh.Content = DayBoxIcons.Draw(weatherAllowed ? DayBoxIcons.Refresh : DayBoxIcons.Locate, 14);
        refresh.MinWidth = 26;
        refresh.MinHeight = 24;
        refresh.Padding = new Thickness(0);
        if (weatherCompactHours) refresh.Margin = new Thickness(0);
        refresh.IsEnabled = weatherLoad is null;
        refresh.ToolTip = command;
        DockPanel.SetDock(refresh, Dock.Right);
        title.Children.Add(refresh);
        if (forecast is { } latest)
        {
            var reference = WeatherDetail($"{latest.Current.LocalTime:M/d HH:mm} {(stale ? "이전 예보" : "기준")}");
            reference.VerticalAlignment = VerticalAlignment.Center;
            reference.Margin = new Thickness(4, 0, 4, 0);
            DockPanel.SetDock(reference, Dock.Right);
            title.Children.Add(reference);
        }
        title.Children.Add(DayBoxIcons.WidgetLabel("날씨", DayBoxIcons.WeatherSun, HomeWidgetKind.Weather,
            badgeVerticalMargin: weatherCompactHours ? 1 : 6));
        AddRow(title);

        if (forecast is { } reading)
        {
            var condition = WeatherCondition(reading.Current.Code);
            var main = new DockPanel();
            var icon = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(8),
                VerticalAlignment = VerticalAlignment.Center, Child = DayBoxIcons.Draw(condition.Icon, 21, "SuccessBrush") };
            icon.SetResourceReference(Border.BackgroundProperty, "SuccessFill");
            main.Children.Add(icon);
            main.Children.Add(new TextBlock { Text = Temperature(reading.Current.Temperature), FontSize = 30,
                Margin = new Thickness(7, 0, 8, 0), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(new TextBlock { Text = condition.Label, FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis });
            if (reading.Daily.FirstOrDefault(day => day.LocalTime.Date == reading.Today(now)) is { } today &&
                (today.High is not null || today.Low is not null))
            {
                var range = WeatherDetail($"최고 {Temperature(today.High)} · 최저 {Temperature(today.Low)}");
                range.Margin = new Thickness(0, 1, 0, 0);
                labels.Children.Add(range);
            }
            var metadata = new WrapPanel { Margin = new Thickness(0, 1, 0, 0) };
            var location = WeatherDetail(stale ? "마지막 조회 위치" : "현재 위치");
            location.Margin = new Thickness(0, 0, 7, 0);
            metadata.Children.Add(location);
            if (weatherShowHourly && reading.Hourly.Length > 0)
            {
                var hours = WeatherDetail(stale ? "마지막 시간별 예보" : $"앞으로 {Math.Min(weatherHourCount, reading.Hourly.Length)}시간");
                hours.Margin = new Thickness(0, 0, 7, 0);
                metadata.Children.Add(hours);
            }
            var attribution = WeatherDetail("");
            var source = new Hyperlink(new Run("Open-Meteo")) { ToolTip = "예보 출처 · Open-Meteo (CC BY 4.0)" };
            source.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
            AutomationProperties.SetName(source, "예보 출처 · Open-Meteo (CC BY 4.0)");
            source.Click += (_, _) =>
            {
                try { using var process = Process.Start(new ProcessStartInfo("https://open-meteo.com/en/licence") { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { }
            };
            attribution.Inlines.Add(source);
            metadata.Children.Add(attribution);
            labels.Children.Add(metadata);
            main.Children.Add(labels);
            AddGap(1, gap);
            AddRow(main);
            if (weatherShowHourly)
            {
                AddGap(2, gap);
                AddRow(WeatherHours(reading, weatherHourColumns, weatherHourCount, weatherCompactHours));
            }
            if (weatherSize == WidgetSize.Large)
            {
                AddGap(2, gap);
                AddRow(WeatherDays(reading, now, weatherCompactDays));
            }
        }

        var status = weatherLoad is not null ? "날씨 불러오는 중" : weatherError;
        if (status is not null || forecast is null)
        {
            var line = WeatherDetail(status ?? "현재 위치를 연결해 주변 예보를 확인하세요.");
            line.TextWrapping = TextWrapping.Wrap;
            line.Margin = new Thickness(0, 5, 0, 0);
            AutomationProperties.SetLiveSetting(line, AutomationLiveSetting.Polite);
            AddRow(line);
        }
        if (forecast is not null) AddGap(1, 0);

        void AddRow(UIElement section)
        {
            Grid.SetRow(section, panel.RowDefinitions.Count);
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.Children.Add(section);
        }

        void AddGap(int weight, double minimum) => panel.RowDefinitions.Add(new RowDefinition
        {
            Height = new GridLength(weight, GridUnitType.Star), MinHeight = minimum
        });
    }

    private static FrameworkElement WeatherHours(WeatherForecast reading, int columns, int count, bool compact)
    {
        if (reading.Hourly.Length == 0) return WeatherDetail("시간별 예보를 받을 수 없습니다.");
        var hours = new System.Windows.Controls.Primitives.UniformGrid { Columns = columns };
        foreach (var hour in reading.Hourly.Take(count))
        {
            var piece = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            piece.Children.Add(WeatherDetail($"{hour.LocalTime:HH:mm}"));
            var condition = DayBoxIcons.Draw(WeatherCondition(hour.Code).Icon, 13, "SuccessBrush");
            var temperature = new TextBlock { Text = Temperature(hour.Temperature), FontSize = 11, FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (compact)
            {
                var summary = new StackPanel { Orientation = Orientation.Horizontal };
                condition.Margin = new Thickness(0, 0, 3, 0);
                summary.Children.Add(condition);
                summary.Children.Add(temperature);
                piece.Children.Add(summary);
            }
            else
            {
                piece.Children.Add(condition);
                piece.Children.Add(temperature);
                piece.Children.Add(WeatherDetail(Chance(hour.RainChance)));
            }
            var tile = new Border { Child = piece, CornerRadius = new CornerRadius(5),
                Padding = new Thickness(1, compact ? 3 : 2, 1, compact ? 3 : 2), Margin = new Thickness(1, compact ? 0 : 1, 1, compact ? 0 : 1) };
            tile.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
            hours.Children.Add(tile);
        }
        return hours;
    }

    private static StackPanel WeatherDays(WeatherForecast reading, DateTimeOffset now, bool compact)
    {
        var section = new StackPanel();
        var heading = WeatherDetail("7일 예보 · 최저 / 최고 · 최대 강수확률");
        heading.Margin = new Thickness(0, 2, 0, 3);
        section.Children.Add(heading);
        if (reading.Daily.Length == 0)
        {
            section.Children.Add(WeatherDetail("일별 예보를 받을 수 없습니다."));
            return section;
        }
        var today = reading.Today(now);
        var list = new Grid();
        list.ColumnDefinitions.Add(new ColumnDefinition());
        if (compact) list.ColumnDefinitions.Add(new ColumnDefinition());
        var rows = compact ? (reading.Daily.Length + 1) / 2 : reading.Daily.Length;
        for (var index = 0; index < rows; index++) list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var index = 0; index < reading.Daily.Length; index++)
        {
            var day = reading.Daily[index];
            var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = 4, MinHeight = 19 };
            row.Children.Add(WeatherDetail(day.LocalTime == today ? "오늘" : $"{day.LocalTime:M/d}"));
            var condition = WeatherCondition(day.Code);
            var icon = DayBoxIcons.Draw(condition.Icon, 13, "SuccessBrush");
            icon.ToolTip = condition.Label;
            row.Children.Add(icon);
            row.Children.Add(WeatherDetail($"{Temperature(day.Low)} / {Temperature(day.High)}"));
            row.Children.Add(WeatherDetail(Chance(day.RainChance)));
            Grid.SetRow(row, index % rows);
            Grid.SetColumn(row, index / rows);
            list.Children.Add(row);
        }
        section.Children.Add(list);
        return section;
    }

    private static TextBlock WeatherDetail(string text)
    {
        var line = new TextBlock { Text = text, FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis };
        line.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        return line;
    }

    private static string Temperature(double? value) => value is { } temperature ? $"{temperature:0}°" : "–";
    private static string Chance(int? value) => value is { } chance ? $"{chance}%" : "–";
    private static (string Icon, string Label) WeatherCondition(int? code) => code switch
    {
        0 => (DayBoxIcons.WeatherSun, "맑음"),
        1 or 2 => (DayBoxIcons.WeatherCloud, "구름 조금"),
        3 => (DayBoxIcons.WeatherCloud, "흐림"),
        45 or 48 => (DayBoxIcons.WeatherCloud, "안개"),
        >= 51 and <= 67 or >= 80 and <= 82 => (DayBoxIcons.WeatherRain, "비"),
        >= 71 and <= 77 or 85 or 86 => (DayBoxIcons.WeatherSnow, "눈"),
        >= 95 and <= 99 => (DayBoxIcons.Spark, "뇌우"),
        _ => (DayBoxIcons.WeatherCloud, "날씨 상태 없음")
    };
}
