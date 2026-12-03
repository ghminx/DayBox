using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DayBox;

internal sealed partial class HomeAssistantWidget
{
    private HomeAssistantEntity Entity(string id) => entities.GetValueOrDefault(id) ?? new(id, "unavailable", default);

    private HomeAssistantCard[] ResolveCards(HomeAssistantTile[] tiles, HomeAssistantCard[]? custom)
    {
        var defaults = DefaultCards(tiles);
        if (custom is null) return defaults;

        var selected = tiles.Select(tile => tile.EntityId).ToHashSet(StringComparer.Ordinal);
        var cards = custom.Select(card => card with
        {
            Anchor = card.Anchor is { } anchor && selected.Contains(anchor) ? anchor : null,
            Parts = card.Parts.Where(part => selected.Contains(part.EntityId)).ToArray()
        }).Where(card => card.Parts.Length != 0).ToList();
        var used = cards.SelectMany(card => card.Parts).ToHashSet();
        foreach (var card in defaults)
        {
            var missing = card.Parts.Where(part =>
                (part.Kind != HomeAssistantPartKind.Entity || entities.ContainsKey(part.EntityId) ||
                    !used.Any(existing => existing.EntityId == part.EntityId)) && used.Add(part)).ToArray();
            if (missing.Length == 0) continue;
            var index = card.Anchor is null ? -1 : cards.FindIndex(value => value.Anchor == card.Anchor);
            if (index >= 0) cards[index] = cards[index] with { Parts = [.. cards[index].Parts, .. missing] };
            else cards.Add(card with { Parts = missing });
        }
        return [.. cards];
    }

    private HomeAssistantCard[] DefaultCards(HomeAssistantTile[] tiles)
    {
        var entries = tiles.Select(tile =>
        {
            var entity = Entity(tile.EntityId);
            return (Tile: tile, Entity: entity, Readings: entity.Domain == "climate" ? ReadClimate(entity) : null);
        }).ToArray();
        var climateSensors = entries.Select(item => item.Readings).OfType<ClimateReadings>()
            .SelectMany(item => new[] { item.TemperatureSensor, item.HumiditySensor }).Where(id => id is not null).ToHashSet();
        var groups = entries.Where(item => item.Tile.Content is not (HomeAssistantTileContent.SeparateChoice or HomeAssistantTileContent.Readings) &&
                Registration(item.Entity)?.DeviceId is not null && (!IsSummary(item.Tile, item.Entity) || !climateSensors.Contains(item.Entity.Id)))
            .GroupBy(item => Registration(item.Entity)!.DeviceId!, item => item.Entity)
            .ToDictionary(group => group.Key, group => PrimaryDeviceEntity(group, deviceRegistry) ?? group.First(), StringComparer.Ordinal);
        var cards = new List<HomeAssistantCard>();
        var groupsAdded = new Dictionary<string, int>(StringComparer.Ordinal);
        var overview = new List<HomeAssistantPart>();
        var overviewIndex = -1;
        foreach (var (tile, entity, readings) in entries)
        {
            if (tile.Content == HomeAssistantTileContent.Readings)
            {
                cards.Add(new(null, tile.Wide, tile.StartRow, null, [new(entity.Id, HomeAssistantPartKind.Readings)]));
                continue;
            }
            var summary = IsSummary(tile, entity);
            if (summary && climateSensors.Contains(entity.Id)) continue;
            var parts = DefaultParts(tile, entity, readings);
            var deviceId = tile.Content == HomeAssistantTileContent.SeparateChoice ? null : Registration(entity)?.DeviceId;
            if (deviceId is not null && groups.GetValueOrDefault(deviceId) is { } anchor)
            {
                if (!groupsAdded.TryGetValue(anchor.Id, out var index))
                {
                    var anchorTile = entries.First(item => item.Entity.Id == anchor.Id && item.Tile.Content != HomeAssistantTileContent.Readings).Tile;
                    groupsAdded[anchor.Id] = index = cards.Count;
                    cards.Add(new(anchor.Id, anchorTile.Wide && anchor.Domain != "climate", anchorTile.StartRow, null, []));
                }
                var existing = cards[index].Parts;
                cards[index] = cards[index] with { Parts = entity.Id == anchor.Id ? [.. parts, .. existing] : [.. existing, .. parts] };
            }
            else if (summary)
            {
                if (overviewIndex < 0) overviewIndex = cards.Count;
                overview.AddRange(parts);
            }
            else
            {
                var primary = entity.Domain is "climate" or "switch" or "light" or "fan" or "humidifier" ? entity.Id : null;
                cards.Add(new(primary, tile.Wide && entity.Domain != "climate", tile.StartRow, null, parts));
            }
        }
        if (entries.Any(item => item.Entity.Domain == "climate") &&
            entries.FirstOrDefault(item => IsLight(item.Entity)).Entity is { } light)
            overview.Add(new(light.Id, HomeAssistantPartKind.LightCount));
        if (overview.Count > 0) cards.Insert(overviewIndex < 0 ? 0 : overviewIndex, new(null, false, false, null, [.. overview]));
        return [.. cards];
    }

    private static HomeAssistantPart[] DefaultParts(HomeAssistantTile tile, HomeAssistantEntity entity, ClimateReadings? readings)
    {
        var parts = new List<HomeAssistantPart>();
        var features = (int)(entity.Number("supported_features") ?? 0);
        var modes = entity.Options("hvac_modes");
        if (entity.Domain is "switch" or "light" or "fan" or "humidifier" ||
            entity.Domain == "climate" && (modes.Contains("off") || (features & 384) == 384))
            parts.Add(new(entity.Id, HomeAssistantPartKind.Power));
        if (entity.Domain == "climate")
        {
            if (tile.Content == HomeAssistantTileContent.Default && readings is not null &&
                (readings.Temperature is not null || readings.Humidity is not null ||
                 readings.TemperatureSensor is not null || readings.HumiditySensor is not null))
                parts.Add(new(entity.Id, HomeAssistantPartKind.Readings));
            if (modes.Any(mode => mode != "off")) parts.Add(new(entity.Id, HomeAssistantPartKind.Mode));
            if (entity.Number("temperature") is not null) parts.Add(new(entity.Id, HomeAssistantPartKind.Temperature));
            if (entity.Options("fan_modes").Length > 0) parts.Add(new(entity.Id, HomeAssistantPartKind.Fan));
        }
        if (entity.Domain == "light" && (entity.Number("brightness") is not null ||
            entity.Options("supported_color_modes").Any(mode => mode is not ("onoff" or "unknown"))))
            parts.Add(new(entity.Id, HomeAssistantPartKind.Brightness));
        if (parts.Count == 0) parts.Add(new(entity.Id));
        return [.. parts];
    }

    private static bool IsLight(HomeAssistantEntity entity) => entity.Domain == "light" ||
        entity.Domain == "switch" && entity.Text("device_class") == "light";

    private string CardTitle(HomeAssistantCard card)
    {
        if (card.Anchor is { } anchor)
        {
            var entity = Entity(anchor);
            return DeviceName(entity) ?? entity.Name;
        }
        if (card.Parts.Length > 1) return "한눈에 보기";
        return PartLabel(card.Parts[0], null);
    }

    private string PartLabel(HomeAssistantPart part, string? anchor)
    {
        var entity = Entity(part.EntityId);
        var caption = part.Kind switch
        {
            HomeAssistantPartKind.Power => "전원",
            HomeAssistantPartKind.Readings => "현재 온습도",
            HomeAssistantPartKind.Mode => "모드",
            HomeAssistantPartKind.Temperature => "설정 온도",
            HomeAssistantPartKind.Fan => "바람 세기",
            HomeAssistantPartKind.Brightness => "밝기",
            HomeAssistantPartKind.LightCount => "조명",
            _ => entity.Name
        };
        var source = DeviceName(entity);
        if (anchor is null) return part.Kind is HomeAssistantPartKind.Entity or HomeAssistantPartKind.LightCount
            ? caption : $"{source ?? entity.Name} {caption}";
        if (anchor == part.EntityId || Registration(Entity(anchor))?.DeviceId is { } id && id == Registration(entity)?.DeviceId)
            return source is not null && caption.StartsWith(source + " ", StringComparison.Ordinal) ? caption[(source.Length + 1)..] : caption;
        return part.Kind is HomeAssistantPartKind.Entity or HomeAssistantPartKind.LightCount ? caption : $"{source ?? entity.Name} {caption}";
    }

    private void DrawCards(HomeAssistantCard[] cards)
    {
        dashboard.Children.Clear();
        dashboard.RowDefinitions.Clear();
        dashboard.ColumnDefinitions.Clear();
        cardViews.Clear();
        partViews.Clear();
        splitZone = null;
        var compactPanel = wide && cards.Any(card => CardWidth(card) == 1) ? new CompactCardPanel(cards) : null;
        var columns = wide ? 2 : 1;
        if (compactPanel is not null) dashboard.Children.Add(compactPanel);
        else for (var i = 0; i < columns; i++) dashboard.ColumnDefinitions.Add(new ColumnDefinition());
        var row = 0;
        var column = 0;
        for (var i = 0; i < cards.Length; i++)
        {
            var span = cards[i].Wide ? columns : 1;
            if (column + span > columns || cards[i].StartRow && column > 0)
            {
                row++;
                column = 0;
            }
            var frame = CardView(cards[i], i);
            frame.VerticalAlignment = VerticalAlignment.Top;
            Place(frame, span);
            cardViews.Add(frame);
            column += span;
        }
        if (editorGesture?.Handle.Kind == EditKind.Part)
        {
            if (column > 0) { row++; column = 0; }
            var split = TileSurface(Label("＋ 별도 타일로 놓기", true));
            split.Padding = new Thickness(10, 8, 10, 8);
            split.MinHeight = 34;
            ((TextBlock)split.Child).HorizontalAlignment = HorizontalAlignment.Center;
            split.SetResourceReference(BorderBrushProperty, "FocusBrush");
            Place(split, columns);
            splitZone = split;
        }

        void Place(Border frame, int span)
        {
            if (compactPanel is not null)
            {
                compactPanel.Children.Add(frame);
                return;
            }
            if (dashboard.RowDefinitions.Count <= row) dashboard.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(frame, row);
            Grid.SetColumn(frame, column);
            Grid.SetColumnSpan(frame, span);
            dashboard.Children.Add(frame);
        }
    }

    private static bool CanBeCompact(HomeAssistantCard card) => card.Parts is [{ Kind: HomeAssistantPartKind.Power }];

    private static int CardWidth(HomeAssistantCard card) => card.Wide ? 4 : card.Compact && CanBeCompact(card) ? 1 : 2;

    private sealed class CompactCardPanel(HomeAssistantCard[] cards) : Panel
    {
        protected override Size MeasureOverride(Size availableSize) =>
            Layout(double.IsFinite(availableSize.Width) ? availableSize.Width : 520, arrange: false);

        protected override Size ArrangeOverride(Size finalSize)
        {
            Layout(finalSize.Width, arrange: true);
            return finalSize;
        }

        private Size Layout(double width, bool arrange)
        {
            const int columns = 4;
            var cell = width / columns;
            var bottoms = new double[columns];
            for (var index = 0; index < InternalChildren.Count; index++)
            {
                var card = index < cards.Length ? cards[index] : null;
                var span = card is null ? columns : CardWidth(card);
                if (card?.StartRow == true) Array.Fill(bottoms, bottoms.Max());
                var column = 0;
                var top = double.PositiveInfinity;
                for (var start = 0; start <= columns - span; start++)
                {
                    var next = 0d;
                    for (var lane = start; lane < start + span; lane++) next = Math.Max(next, bottoms[lane]);
                    if (next >= top) continue;
                    column = start;
                    top = next;
                }
                var child = InternalChildren[index];
                var cardWidth = cell * span;
                if (!arrange) child.Measure(new Size(cardWidth, double.PositiveInfinity));
                var height = child.DesiredSize.Height;
                if (arrange) child.Arrange(new Rect(cell * column, top, cardWidth, height));
                Array.Fill(bottoms, top + height, column, span);
            }
            return new Size(width, bottoms.Max());
        }
    }

    private Border CardView(HomeAssistantCard card, int index)
    {
        var editing = editor is not null;
        var title = CardTitle(card);
        var panel = new DockPanel();
        var powerInHeader = card.Parts[0] is { Kind: HomeAssistantPartKind.Power } power && power.EntityId == card.Anchor;
        var centerContent = powerInHeader && CanBeCompact(card);
        if (centerContent) panel.VerticalAlignment = VerticalAlignment.Center;
        var frame = TileSurface(panel);
        panel.Margin = frame.Padding;
        frame.Padding = new Thickness(0);
        var shell = new Grid();
        frame.Child = shell;
        shell.Children.Add(panel);
        frame.MinHeight = card.Height ?? 0;
        AutomationProperties.SetName(frame, title);
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, centerContent ? 0 : 6), MinHeight = 34 };
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        if (powerInHeader)
        {
            var powerView = PartView(card, index, 0, headerPower: true);
            DockPanel.SetDock(powerView, Dock.Right);
            header.Children.Add(powerView);
        }
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var label = Label(title);
        label.FontWeight = FontWeights.SemiBold;
        label.FontSize = 15;
        names.Children.Add(label);
        if (powerInHeader) names.Children.Add(Label(State(Entity(card.Parts[0].EntityId)), true));
        if (editing)
        {
            var grip = EditorGrip($"{title} 카드 이동", new(EditKind.Card, index), frame, names);
            grip.HorizontalContentAlignment = HorizontalAlignment.Left;
            header.Children.Add(grip);
        }
        else header.Children.Add(names);

        var start = powerInHeader ? 1 : 0;
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition());
        body.ColumnDefinitions.Add(new ColumnDefinition());
        panel.Children.Add(body);
        for (var i = start; i < card.Parts.Length; i++)
            body.Children.Add(PartView(card, index, i));

        var lastWidth = double.NaN;
        void LayoutParts(double width)
        {
            if (!double.IsNaN(lastWidth) && (lastWidth >= 300) == (width >= 300)) return;
            lastWidth = width;
            body.RowDefinitions.Clear();
            var row = 0;
            var column = 0;
            for (var i = 0; i < body.Children.Count; i++)
            {
                var compact = width >= 300 && card.Parts[start + i].Kind is HomeAssistantPartKind.Temperature or HomeAssistantPartKind.Fan;
                var span = compact ? 1 : 2;
                if (column + span > 2) { row++; column = 0; }
                if (body.RowDefinitions.Count <= row)
                    body.RowDefinitions.Add(new RowDefinition { Height = card.Height is null ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
                Grid.SetRow(body.Children[i], row);
                Grid.SetColumn(body.Children[i], column);
                Grid.SetColumnSpan(body.Children[i], span);
                if (body.Children[i] is FrameworkElement element)
                    element.Margin = new Thickness(column == 1 ? 3 : 0, row == 0 ? 0 : 5, column == 0 && compact ? 3 : 0, 0);
                column += span;
            }
        }
        LayoutParts(0);
        body.SizeChanged += (_, e) => LayoutParts(e.NewSize.Width);

        if (editing)
        {
            if (wide)
            {
                AddResizeGrip(EditKind.Left, HorizontalAlignment.Left, VerticalAlignment.Center);
                AddResizeGrip(EditKind.Right, HorizontalAlignment.Right, VerticalAlignment.Center);
            }
            AddResizeGrip(EditKind.Height, HorizontalAlignment.Center, VerticalAlignment.Bottom);
        }
        if (editorGesture is { } drag && drag.Handle.Card == index && drag.Handle.Kind == EditKind.Card)
            frame.Opacity = .38;
        return frame;

        void AddResizeGrip(EditKind kind, HorizontalAlignment horizontal, VerticalAlignment vertical)
        {
            var grip = ResizeGrip(kind == EditKind.Height ? $"{title} 높이 조절" : $"{title} 너비 조절", new(kind, index), frame);
            grip.HorizontalAlignment = horizontal;
            grip.VerticalAlignment = vertical;
            shell.Children.Add(grip);
        }
    }

    private FrameworkElement PartView(HomeAssistantCard card, int cardIndex, int position, bool headerPower = false)
    {
        var part = card.Parts[position];
        var entity = Entity(part.EntityId);
        var label = PartLabel(part, card.Anchor);
        var body = PartControl(card, part, entity, label, headerPower);
        if (editor is null) return body;
        var map = new DockPanel();
        var grip = EditorGrip($"{CardTitle(card)} · {label} 이동", new(EditKind.Part, cardIndex, position), map);
        grip.Width = 21;
        grip.Margin = new Thickness(0, 0, 3, 0);
        DockPanel.SetDock(grip, Dock.Left);
        map.Children.Add(grip);
        map.Children.Add(body);
        partViews.Add(new(cardIndex, position, map));
        if (editorGesture is { } drag && drag.Handle == new EditHandle(EditKind.Part, cardIndex, position)) map.Opacity = .38;
        return map;
    }

    private FrameworkElement PartControl(HomeAssistantCard card, HomeAssistantPart part, HomeAssistantEntity entity, string label, bool headerPower)
    {
        var enabled = editor is null && available && entity.State is not ("unavailable" or "unknown");
        var powered = entity.State != "off";
        var actionHeight = card.Height is { } height ? Math.Clamp(height * .16, 32, 62) : 32;
        switch (part.Kind)
        {
            case HomeAssistantPartKind.Power:
                var power = PowerControl(entity, enabled, powered, card.Height);
                if (headerPower && CanBeCompact(card)) power.Margin = new Thickness(4, 0, 0, 0);
                if (headerPower) return power;
                var line = new DockPanel();
                DockPanel.SetDock(power, Dock.Right);
                line.Children.Add(power);
                line.Children.Add(Label(card.Anchor is null && card.Parts.Length == 1 ? State(entity) : $"{label} · {State(entity)}", true));
                return ControlSurface(line);
            case HomeAssistantPartKind.Readings:
                return ClimateMetrics(ReadClimate(entity), true);
            case HomeAssistantPartKind.Mode:
                return ChoiceOrState(entity, label, "mode", entity.State, entity.Options("hvac_modes").Where(mode => mode != "off").ToArray(), enabled && powered, actionHeight);
            case HomeAssistantPartKind.Fan:
                return ChoiceOrState(entity, label, "fan", entity.Text("fan_mode"), entity.Options("fan_modes"), enabled && powered, actionHeight);
            case HomeAssistantPartKind.Temperature:
                return TemperatureControl(entity, enabled && powered, actionHeight);
            case HomeAssistantPartKind.Brightness:
                var slider = new Slider { Minimum = 1, Maximum = 100, Value = Math.Clamp(Math.Round((entity.Number("brightness") ?? 255) * 100 / 255), 1, 100),
                    MinHeight = actionHeight, IsEnabled = enabled, TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true };
                AutomationProperties.SetName(slider, $"{entity.Name} 밝기");
                slider.PreviewMouseLeftButtonUp += async (_, _) => await ActAsync(entity, "brightness", (int)slider.Value);
                slider.PreviewKeyUp += async (_, e) => { if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down) await ActAsync(entity, "brightness", (int)slider.Value); };
                return ControlSurface(slider);
            case HomeAssistantPartKind.LightCount:
                var count = (editor?.Tiles ?? selection).Count(tile => IsLight(Entity(tile.EntityId)) && Entity(tile.EntityId).State == "on");
                return MetricCell("조명", available ? $"{count}개 켜짐" : "—", LightIcon, "WidgetAmberBrush");
        }
        if (entity.Domain == "select")
            return ChoiceOrState(entity, card.Anchor is null && card.Parts.Length == 1 ? null : label,
                "option", available ? entity.State : null, entity.Options("options"), enabled, actionHeight);
        return ControlSurface(Label(card.Anchor is null && card.Parts.Length == 1 ? State(entity) : $"{label} · {State(entity)}", true));
    }

    private Button PowerControl(HomeAssistantEntity entity, bool enabled, bool powered, int? height)
    {
        async void Toggle()
        {
            var climateMode = powered ? "off" : entity.Options("hvac_modes").FirstOrDefault(mode => mode != "off");
            var features = (int)(entity.Number("supported_features") ?? 0);
            if (entity.Domain == "climate" && (features & (powered ? 128 : 256)) == 0 && climateMode is not null)
                await ActAsync(entity, "mode", climateMode);
            else await ActAsync(entity, powered ? "off" : "on");
        }
        var size = height is { } pixels ? Math.Clamp(pixels * .14, 36, 48) : 36;
        var power = IconControl($"{entity.Name} 전원", DayBoxIcons.Power, Toggle);
        power.MinWidth = 0;
        power.Width = power.Height = size;
        power.IsEnabled = enabled;
        if (available && powered && entity.State is not ("unavailable" or "unknown")) power.SetResourceReference(Control.BackgroundProperty, "SelectionBrush");
        return power;
    }

    private FrameworkElement TemperatureControl(HomeAssistantEntity entity, bool enabled, double height)
    {
        if (entity.Number("temperature") is not { } target) return ControlSurface(Label("설정 온도 · —", true));
        var step = Math.Clamp(entity.Number("target_temp_step") ?? 1, .1, 10);
        var min = entity.Number("min_temp") ?? double.MinValue;
        var max = entity.Number("max_temp") ?? double.MaxValue;
        var row = new DockPanel();
        foreach (var change in new[] { -step, step })
        {
            var button = CalendarDialogs.DialogButton(change < 0 ? "−" : "+", async () => await ActAsync(entity, "temperature", target + change));
            AutomationProperties.SetName(button, change < 0 ? "목표 온도 낮추기" : "목표 온도 높이기");
            button.IsEnabled = enabled && target + change >= min && target + change <= max;
            button.MinWidth = 25;
            button.MinHeight = height;
            button.Padding = new Thickness(3, 0, 3, 0);
            button.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(button, change < 0 ? Dock.Left : Dock.Right);
            row.Children.Add(button);
        }
        var setting = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var caption = Label("설정 온도", true);
        caption.TextAlignment = TextAlignment.Center;
        caption.FontSize = 10;
        var value = Label(target.ToString("0.##", CultureInfo.CurrentCulture) + "°");
        value.TextAlignment = TextAlignment.Center;
        value.FontWeight = FontWeights.SemiBold;
        setting.Children.Add(caption);
        setting.Children.Add(value);
        row.Children.Add(setting);
        return ControlSurface(row);
    }

    private Border ChoiceOrState(HomeAssistantEntity entity, string? label, string action, string? selected, string[] values, bool enabled, double height)
    {
        if (values.Length == 0) return ControlSurface(Label(label is null ? State(entity) : $"{label} · {State(entity)}", true));
        var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        if (label is not null)
        {
            var caption = Label(label, true);
            caption.Margin = new Thickness(0, 0, 6, 0);
            caption.FontSize = 11;
            DockPanel.SetDock(caption, Dock.Left);
            row.Children.Add(caption);
        }
        var combo = new ComboBox { IsEnabled = enabled, Opacity = enabled ? 1 : .78, MinHeight = height, MinWidth = 64,
            SelectedValuePath = "Tag", HorizontalAlignment = label is null ? HorizontalAlignment.Stretch : HorizontalAlignment.Right };
        var lgChoice = entity.Domain == "select" && Registration(entity)?.Platform == "lg_thinq";
        foreach (var value in values) combo.Items.Add(new ComboBoxItem { Tag = value, Content = value switch
        {
            "cool" => "냉방", "heat" => "난방", "dry" => "제습", "fan_only" => "송풍",
            "off" => "꺼짐", "auto" => "자동", "low" => "약", "medium" => "중", "high" => "강", "sleep" => "취침",
            "clean" when lgChoice => "단일", "mid" when lgChoice => "중", "power" when lgChoice => "터보", _ => value
        } });
        if (values.Contains(selected)) combo.SelectedValue = selected;
        else
        {
            combo.Items.Insert(0, new ComboBoxItem { Content = selected == "off" ? "꺼짐" : "—", IsEnabled = false });
            combo.SelectedIndex = 0;
        }
        AutomationProperties.SetName(combo, action == "option" ? entity.Name : label ?? entity.Name);
        combo.SelectionChanged += async (_, _) => { if (combo.SelectedValue is string value) await ActAsync(entity, action, value); };
        row.Children.Add(combo);
        return ControlSurface(row);
    }
}
