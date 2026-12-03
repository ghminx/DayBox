using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Media = System.Windows.Media;

namespace DayBox;

internal sealed class TrayMenu : Forms.ContextMenuStrip
{
    private static readonly Font MenuFont = new("Malgun Gothic", 10.5f);
    private static readonly Font StatusFont = new("Malgun Gothic", 9f);

    internal TrayMenu(TrayMenuRenderer renderer)
    {
        Renderer = renderer;
        ShowImageMargin = false;
        ShowCheckMargin = false;
        Font = MenuFont;
    }

    internal Forms.ToolStripMenuItem AddItem(string text, string glyph, Action? click = null)
    {
        var item = new Forms.ToolStripMenuItem(text) { Tag = glyph, Font = glyph.Length == 0 ? StatusFont : MenuFont };
        if (click is not null) item.Click += (_, _) => click();
        Items.Add(item);
        return item;
    }

    protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
    {
        SuspendLayout();
        Padding = new Forms.Padding(Scale(this, 5));
        MinimumSize = new Size(Scale(this, 224), 0);
        foreach (Forms.ToolStripItem item in Items)
        {
            if (item is not Forms.ToolStripMenuItem) continue;
            int vertical = item.Tag is "" ? 4 : 9;
            item.Padding = new Forms.Padding(Scale(this, 32), Scale(this, vertical), Scale(this, 28), Scale(this, vertical));
        }
        ResumeLayout(true);
        base.OnOpening(e);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using var clip = TrayMenuRenderer.Rounded(new Rectangle(0, 0, Width, Height), Scale(this, 11));
        Region = new Region(clip);
    }

    internal static int Scale(Forms.ToolStrip? menu, int value) => (value * (menu?.DeviceDpi ?? 96) + 48) / 96;
}

internal sealed class TrayMenuRenderer : Forms.ToolStripRenderer, IDisposable
{
    private readonly Dictionary<(string Glyph, int Size, Color Color), Bitmap> icons = new();

    protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
    {
        using var surface = new SolidBrush(Theme("CardBrush"));
        e.Graphics.FillRectangle(surface, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
    {
        var bounds = e.ToolStrip.ClientRectangle;
        bounds.Width--;
        bounds.Height--;
        using var border = Rounded(bounds, TrayMenu.Scale(e.ToolStrip, 11));
        using var pen = new Pen(Theme("OutlineBrush"));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.DrawPath(pen, border);
    }

    protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Enabled || (!e.Item.Selected && !e.Item.Pressed)) return;
        var bounds = new Rectangle(0, 0, VisibleWidth(e.Item), e.Item.Height);
        bounds.Inflate(-TrayMenu.Scale(e.ToolStrip, 5), 0);
        using var shape = Rounded(bounds, TrayMenu.Scale(e.ToolStrip, 6));
        using var fill = new SolidBrush(Theme("TraySelectionBrush"));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillPath(fill, shape);
    }

    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item is not Forms.ToolStripMenuItem item || item.Tag is not string glyph)
        {
            base.OnRenderItemText(e);
            return;
        }

        var status = glyph.Length == 0;
        var regular = Theme("TextBrush");
        var muted = Theme("MutedBrush");
        var iconSize = TrayMenu.Scale(e.ToolStrip, 17);
        var iconLeft = TrayMenu.Scale(e.ToolStrip, 10);
        var iconTop = (item.Height - iconSize) / 2;
        var right = VisibleWidth(item);
        if (status)
        {
            int dotSize = TrayMenu.Scale(e.ToolStrip, 6);
            using var fill = new SolidBrush(Theme("SuccessBrush"));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(fill, iconLeft + (iconSize - dotSize) / 2, (item.Height - dotSize) / 2, dotSize, dotSize);
        }
        else
        {
            DrawIcon(e.Graphics, glyph, iconSize, muted, iconLeft, iconTop);
            if (item.HasDropDownItems)
            {
                var arrow = item.DropDownDirection == Forms.ToolStripDropDownDirection.Left ? DayBoxIcons.Left : DayBoxIcons.Right;
                DrawIcon(e.Graphics, arrow, iconSize, muted, right - iconLeft - iconSize, iconTop);
            }
            else if (item.Checked)
                DrawIcon(e.Graphics, DayBoxIcons.Check, iconSize, Theme("SuccessBrush"), right - iconLeft - iconSize, iconTop);
        }

        var textLeft = TrayMenu.Scale(e.ToolStrip, 37);
        var textWidth = Math.Max(0, right - textLeft - TrayMenu.Scale(e.ToolStrip, item.HasDropDownItems || item.Checked ? 28 : 8));
        var textBounds = new Rectangle(textLeft, 0, textWidth, item.Height);
        Forms.TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, textBounds, item.Enabled ? regular : muted,
            Forms.TextFormatFlags.NoPrefix | Forms.TextFormatFlags.NoPadding | Forms.TextFormatFlags.SingleLine |
            Forms.TextFormatFlags.VerticalCenter | Forms.TextFormatFlags.EndEllipsis);
    }

    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e) { }

    protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e) { }

    protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Theme("OutlineBrush"));
        int margin = TrayMenu.Scale(e.ToolStrip, 10);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, margin, y, VisibleWidth(e.Item) - margin, y);
    }

    // 기본 항목 폭이 팝업의 실제 클라이언트 폭을 넘어가는 고배율 환경에서 오른쪽 아이콘의 잘림 방지
    private static int VisibleWidth(Forms.ToolStripItem item) => item.GetCurrentParent() is { } strip
        ? Math.Min(item.Width, strip.ClientSize.Width - item.Bounds.Left)
        : item.Width;

    private void DrawIcon(Graphics graphics, string glyph, int size, Color color, int x, int y)
    {
        var key = (glyph, size, color);
        if (!icons.TryGetValue(key, out var bitmap))
        {
            var drawing = new Media.DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                context.PushTransform(new Media.ScaleTransform(size / 24.0, size / 24.0));
                var pen = new Media.Pen(new Media.SolidColorBrush(Media.Color.FromArgb(color.A, color.R, color.G, color.B)), 1.75)
                {
                    StartLineCap = Media.PenLineCap.Round, EndLineCap = Media.PenLineCap.Round, LineJoin = Media.PenLineJoin.Round
                };
                context.DrawGeometry(null, pen, Media.Geometry.Parse(glyph));
            }
            var source = new RenderTargetBitmap(size, size, 96, 96, Media.PixelFormats.Pbgra32);
            source.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            stream.Position = 0;
            using var decoded = new Bitmap(stream);
            icons.Add(key, bitmap = new Bitmap(decoded));
        }

        graphics.DrawImageUnscaled(bitmap, x, y);
    }

    private static Color Theme(string key)
    {
        var color = ((Media.SolidColorBrush)App.ThemeBrush(key)).Color;
        return Color.FromArgb(color.A, color.R, color.G, color.B);
    }

    internal static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Max(1, Math.Min(2 * radius, Math.Min(bounds.Width, bounds.Height)));
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        foreach (var bitmap in icons.Values) bitmap.Dispose();
        icons.Clear();
    }
}
