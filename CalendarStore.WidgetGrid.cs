using System;
using System.Linq;

namespace DayBox;

internal sealed record WidgetCell(int X, int Y, int Width, int Height)
{
    internal bool Overlaps(WidgetCell other) =>
        X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
}

internal static class WidgetGrid
{
    internal const int MaxRows = 640;

    internal static int Columns(bool wide) => wide ? 6 : 3;
    internal static int MinimumWidth(HomeWidgetKind kind) => kind == HomeWidgetKind.Clock ? 1 : 2;
    internal const int MinimumHeight = 3;

    internal static bool Fits(WidgetCell cell, HomeWidgetKind kind, bool wide) =>
        cell.X >= 0 && cell.Y >= 0 && cell.Width >= MinimumWidth(kind) && cell.Height >= MinimumHeight &&
        cell.X <= Columns(wide) - cell.Width && cell.Y <= MaxRows - cell.Height;

    internal static WidgetCell[] Arrange(HomeWidget[] widgets, bool wide) => Arrange(widgets, wide, allowOverflow: true)!;

    internal static bool CanApply(HomeWidget[] widgets) => Arrange(widgets, wide: false, allowOverflow: false) is not null;

    private static WidgetCell[]? Arrange(HomeWidget[] widgets, bool wide, bool allowOverflow)
    {
        var slots = new WidgetCell?[widgets.Length];
        for (var index = 0; index < widgets.Length; index++)
        {
            var cell = wide ? widgets[index].WideCell : widgets[index].NarrowCell;
            if (cell is not null && Fits(cell, widgets[index].Kind, wide) &&
                !slots.Any(other => other is not null && cell.Overlaps(other))) slots[index] = cell;
        }
        var order = Enumerable.Range(0, widgets.Length);
        if (!wide)
        {
            var wideSlots = Arrange(widgets, wide: true, allowOverflow);
            if (wideSlots is null) return null;
            order = order.OrderBy(index => wideSlots[index].Y).ThenBy(index => wideSlots[index].X);
        }

        foreach (var index in order)
        {
            if (slots[index] is not null) continue;
            var widget = widgets[index];
            var columns = Columns(wide);
            var width = WebWidgetSite.Supports(widget.Kind) || widget.Kind is HomeWidgetKind.Processes or HomeWidgetKind.Brightness || widget.FullWidth ? columns :
                widget.Size == WidgetSize.Small ? MinimumWidth(widget.Kind) :
                widget.Kind == HomeWidgetKind.Clock ? 2 : 3;
            var height = WebWidgetSite.Supports(widget.Kind) ? 5 : widget.Size switch
            {
                WidgetSize.Small => 3,
                WidgetSize.Large => wide ? 7 : 6,
                _ => widget.Kind switch
                {
                    HomeWidgetKind.Agenda when wide => 7, HomeWidgetKind.Agents when !wide => 4,
                    HomeWidgetKind.Clock => 3, HomeWidgetKind.Processes => 8,
                    HomeWidgetKind.Brightness or HomeWidgetKind.Batteries => 7, _ => 5
                }
            };
            if (!wide && widget.WideCell is { } reference)
            {
                width = Math.Min(columns, Math.Max(MinimumWidth(widget.Kind), (reference.Width + 1) / 2));
                height = Math.Min(reference.Height, height);
            }
            for (var y = 0; y <= MaxRows - height && slots[index] is null; y++)
            for (var x = 0; x <= columns - width; x++)
            {
                var candidate = new WidgetCell(x, y, width, height);
                if (slots.Any(other => other is not null && candidate.Overlaps(other))) continue;
                slots[index] = candidate;
                break;
            }
            if (slots[index] is not null) continue;
            if (!allowOverflow) return null;
            // 이전 저장 구성의 카드를 보존하기 위한 편집 범위 밖 임시 배치
            var bottom = slots.Max(cell => cell is null ? 0 : cell.Y + cell.Height);
            slots[index] = new WidgetCell(0, Math.Max(MaxRows, bottom), width, height);
        }
        return slots.Select(cell => cell!).ToArray();
    }

    internal static WidgetCell Transform(WidgetCell start, bool wide, HomeWidgetKind kind, int edgeX, int edgeY, int dx, int dy)
    {
        var columns = Columns(wide);
        if (edgeX == 0 && edgeY == 0)
            return start with { X = Math.Clamp(start.X + dx, 0, columns - start.Width),
                Y = Math.Clamp(start.Y + dy, 0, MaxRows - start.Height) };
        var minimumWidth = MinimumWidth(kind);
        var left = edgeX < 0 ? Math.Clamp(start.X + dx, 0, start.X + start.Width - minimumWidth) : start.X;
        var right = edgeX > 0 ? Math.Clamp(start.X + start.Width + dx, left + minimumWidth, columns) : start.X + start.Width;
        var top = edgeY < 0 ? Math.Clamp(start.Y + dy, 0, start.Y + start.Height - MinimumHeight) : start.Y;
        var bottom = edgeY > 0 ? Math.Clamp(start.Y + start.Height + dy, top + MinimumHeight, MaxRows) : start.Y + start.Height;
        return new(left, top, right - left, bottom - top);
    }

    internal static WidgetSize Density(double width, double height, HomeWidgetKind? kind = null) =>
        width >= 304 && height >= 239 ? WidgetSize.Large :
        width >= 224 && height >= (kind == HomeWidgetKind.Weather ? 175 : 151) ? WidgetSize.Medium : WidgetSize.Small;
}
