using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DayBox;

internal static class DayBoxIcons
{
    internal const string Left = "M14 5l-7 7 7 7";
    internal const string Right = "M10 5l7 7-7 7";
    internal const string Close = "M5 5l14 14 M19 5L5 19";
    internal const string Plus = "M12 5v14 M5 12h14";
    internal const string Check = "M5 12l4 4L19 6";
    internal const string Tune = "M3 7h18 M3 17h18 M8 4v6 M16 14v6";
    internal const string Grid = "M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z";
    internal const string Gear = "M9.5 3.5h5l.6 2.4 1.1.6 2.4-.7 2.5 4.3-1.8 1.7v1.2l1.8 1.7-2.5 4.3-2.4-.7-1.1.6-.6 2.4h-5l-.6-2.4-1.1-.6-2.4.7-2.5-4.3 1.8-1.7v-1.2L2.9 10.1l2.5-4.3 2.4.7 1.1-.6z M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0";
    internal const string Calendar = "M5 5h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2z M3 10h18 M7 3v4 M17 3v4 M8 14h2 M14 14h2 M8 17h2";
    internal const string Edit = "M4 16l-1 5 5-1L21 7l-4-4z M14 6l4 4";
    internal const string Database = "M3 6a9 3 0 1 0 18 0a9 3 0 1 0-18 0 M3 6v12a9 3 0 0 0 18 0V6 M3 12a9 3 0 0 0 18 0";
    internal const string Monitor = "M3 4h18v13H3z M12 17v4 M8 21h8";
    internal const string Battery = "M2 6h18v12H2z M22 10v4 M6 10v4 M10 10v4 M14 10v4";
    internal const string Keyboard = "M2 6h20v12H2z M6 10h1 M10 10h1 M14 10h1 M18 10h1 M6 14h1 M10 14h8";
    internal const string Mouse = "M12 2a6 6 0 0 1 6 6v8a6 6 0 0 1-12 0V8a6 6 0 0 1 6-6z M12 6v4";
    internal const string Spark = "M12 2l2.7 7.3L22 12l-7.3 2.7L12 22l-2.7-7.3L2 12l7.3-2.7z";
    internal const string Refresh = "M20 4v6h-6 M20 10a8 8 0 1 0 0 5";
    internal const string External = "M13 4h7v7 M20 4l-9 9 M20 14v6H4V4h6";
    internal const string Code = "M8 6l-6 6 6 6 M16 6l6 6-6 6 M14 4l-4 16";
    internal const string Speaker = "M3 9h4l5-4v14l-5-4H3z M15 9a4 4 0 0 1 0 6 M18 6a8 8 0 0 1 0 12";
    internal const string Headphones = "M4 13v-2a8 8 0 0 1 16 0v2 M4 13h4v6H4z M16 13h4v6h-4z";
    internal const string Upload = "M12 15V3 M7 8l5-5 5 5 M4 14v6h16v-6";
    internal const string Download = "M12 3v12 M7 10l5 5 5-5 M4 15v5h16v-5";
    internal const string Info = "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0 M12 11v6 M12 7v1";
    internal const string Mic = "M9 6a3 3 0 0 1 6 0v6a3 3 0 0 1-6 0z M5 11v1a7 7 0 0 0 14 0v-1 M12 19v3 M9 22h6";
    internal const string List = "M8 5h13 M8 12h13 M8 19h13 M3 5h1 M3 12h1 M3 19h1";
    internal const string Move = "M12 2v20 M2 12h20 M9 5l3-3 3 3 M9 19l3 3 3-3 M5 9l-3 3 3 3 M19 9l3 3-3 3";
    internal const string Eye = "M2 12c3-5 6-7 10-7s7 2 10 7c-3 5-6 7-10 7s-7-2-10-7z M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0";
    internal const string Power = "M12 3v9 M18 6a9 9 0 1 1-12 0";
    internal const string Clock = "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0 M12 6v6l4 2";
    internal const string House = "M3 10l9-7 9 7v11H3z M9 21v-7h6v7";
    internal const string Star = "M12 3l2.8 6.1 6.7.8-4.9 4.6 1.3 6.6-5.9-3.3-5.9 3.3 1.3-6.6-4.9-4.6 6.7-.8z";
    internal const string Locate = "M18 12a6 6 0 1 1-12 0 6 6 0 1 1 12 0 M14 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0 M12 3v3 M12 18v3 M3 12h3 M18 12h3";
    internal const string WeatherSun = "M17 12a5 5 0 1 1-10 0 5 5 0 1 1 10 0 M12 2v2 M12 20v2 M2 12h2 M20 12h2 M5 5l1.5 1.5 M17.5 17.5l1.5 1.5 M19 5l-1.5 1.5 M6.5 17.5L5 19";
    internal const string WeatherCloud = "M7 18h10a4 4 0 1 0-.6-8A5.5 5.5 0 0 0 6 11a3.6 3.6 0 0 0 1 7Z";
    internal const string WeatherRain = "M6 15a3 3 0 0 1 .5-6 5 5 0 0 1 9.5-1 3.5 3.5 0 1 1 2.5 7 M9 16l-2 4 M14 16l-2 4 M19 16l-2 4";
    internal const string WeatherSnow = "M12 2v20 M3.3 7l17.4 10 M3.3 17 20.7 7 M9 4l3 3 3-3 M9 20l3-3 3 3";
    internal const string Metrics = "M4 4v16h17 M8 16v-4 M12 16V8 M16 16v-6 M20 16V5";

    internal static Path Draw(string data, double size = 15, string color = "TextBrush")
    {
        var glyph = new Path
        {
            Data = Geometry.Parse(data), Width = size, Height = size, Stretch = Stretch.Uniform,
            StrokeThickness = 1.55, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        glyph.SetResourceReference(Shape.StrokeProperty, color);
        return glyph;
    }

    internal static FrameworkElement Label(string text, string data, bool bold = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var glyph = Draw(data, 13);
        glyph.Margin = new Thickness(0, 0, 6, 0);
        row.Children.Add(glyph);
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (bold) label.FontWeight = FontWeights.Bold;
        row.Children.Add(label);
        return row;
    }

    internal static void SetButtonLabel(Button button, string text, string data)
    {
        var label = (StackPanel)Label(text, data);
        ((Path)label.Children[0]).SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground)) { Source = button });
        button.Content = label;
        AutomationProperties.SetName(button, text);
    }

    internal static Border Badge(string data)
    {
        var glyph = Draw(data, 15, "FocusBrush");
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        var badge = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(7), Child = glyph, VerticalAlignment = VerticalAlignment.Center };
        badge.SetResourceReference(Border.BackgroundProperty, "SelectionBrush");
        return badge;
    }

    internal static string WidgetAccent(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.Clock => "WidgetSkyBrush",
        HomeWidgetKind.Network or HomeWidgetKind.Weather or HomeWidgetKind.Batteries => "SuccessBrush",
        HomeWidgetKind.Note or HomeWidgetKind.Brightness => "WidgetAmberBrush",
        _ => "AccentBrush"
    };

    internal static DockPanel WidgetLabel(string text, string data, HomeWidgetKind kind, double badgeVerticalMargin = 6)
    {
        var accent = WidgetAccent(kind);
        var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var badge = new Grid { Width = 23, Height = 23, Margin = new Thickness(0, badgeVerticalMargin, 6, badgeVerticalMargin) };
        var tint = new Border { CornerRadius = new CornerRadius(6), Opacity = .15 };
        tint.SetResourceReference(Border.BackgroundProperty, accent);
        badge.Children.Add(tint);
        badge.Children.Add(Draw(data, 14, accent));
        row.Children.Add(badge);
        row.Children.Add(new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return row;
    }
}
