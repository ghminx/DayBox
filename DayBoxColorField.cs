using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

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
            using var picker = new Forms.ColorDialog
            {
                FullOpen = true, Color = System.Drawing.Color.FromArgb(initial.R, initial.G, initial.B)
            };
            if (picker.ShowDialog() == Forms.DialogResult.OK)
                Value = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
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
