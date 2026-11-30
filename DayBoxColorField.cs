using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DayBox;

internal sealed class DayBoxColorField : Button
{
    private readonly Border swatch = new() { Height = 20, CornerRadius = new CornerRadius(4) };
    private readonly string themeKey;
    private string? value;

    internal event EventHandler? ColorChanged;

    internal DayBoxColorField(string? value, string themeKey)
    {
        this.themeKey = themeKey;
        SetResourceReference(StyleProperty, typeof(Button));
        Content = swatch;
        Padding = new Thickness(4);
        MinHeight = 34;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Value = value;
        Click += (_, _) =>
        {
            var initial = ((SolidColorBrush)swatch.Background).Color;
            var form = new StackPanel { Margin = new Thickness(18) };
            var (window, error) = CalendarDialogs.CreateWindow("색상 선택", form, 380, Window.GetWindow(this));
            var preview = new Border { Height = 38, CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(initial) };
            var hex = CalendarDialogs.Input($"#{initial.R:X2}{initial.G:X2}{initial.B:X2}");
            hex.MaxLength = 7;
            form.Children.Add(preview);
            CalendarDialogs.AddField(form, "색상 코드", hex);
            var channels = new[] { Channel("빨강", initial.R), Channel("초록", initial.G), Channel("파랑", initial.B) };
            var updating = false;
            hex.TextChanged += (_, _) =>
            {
                if (!CalendarOptions.IsColor(hex.Text)) return;
                preview.Background = ProductPanel.BrushFrom(hex.Text);
                if (updating || preview.Background is not SolidColorBrush brush) return;
                updating = true;
                channels[0].Value = brush.Color.R;
                channels[1].Value = brush.Color.G;
                channels[2].Value = brush.Color.B;
                updating = false;
                error.Text = "";
            };
            foreach (var channel in channels) channel.ValueChanged += (_, _) =>
            {
                if (updating) return;
                updating = true;
                hex.Text = $"#{(int)channels[0].Value:X2}{(int)channels[1].Value:X2}{(int)channels[2].Value:X2}";
                updating = false;
                error.Text = "";
            };
            form.Children.Add(error);
            CalendarDialogs.AddActions(form, window, "색상 적용", () =>
            {
                if (CalendarOptions.IsColor(hex.Text)) window.DialogResult = true;
                else error.Text = "색상 코드를 #RRGGBB 형식으로 입력하세요.";
            });
            if (window.ShowDialog() == true) Value = hex.Text;

            Slider Channel(string name, byte initialValue)
            {
                var slider = new Slider { Minimum = 0, Maximum = 255, Value = initialValue, IsSnapToTickEnabled = true, TickFrequency = 1 };
                CalendarDialogs.AddField(form, name, slider);
                return slider;
            }
        };
    }

    internal string? Value
    {
        get => value;
        set
        {
            this.value = value;
            if (value is null) swatch.SetResourceReference(Border.BackgroundProperty, themeKey);
            else swatch.Background = ProductPanel.BrushFrom(value);
            ToolTip = value ?? "테마 기본색";
            ColorChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
