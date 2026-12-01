using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace DayBox;

internal sealed record WidgetCell(int X, int Y, int Width, int Height,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AutoHeight = false)
{
    internal bool Overlaps(WidgetCell other) =>
        X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
}

internal static class WidgetGrid
{
    internal const int MaxRows = 640;
    internal const int RowPitch = 40;

    internal static int Columns(bool wide) => wide ? 6 : 3;
    internal static int MinimumWidth(HomeWidgetKind kind) => kind == HomeWidgetKind.Clock ? 1 : 2;
    internal const int MinimumHeight = 3;

    internal static (int Width, int Height) MinimumPixels(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.Agenda => (204, 112), HomeWidgetKind.Favorites => (196, 112), HomeWidgetKind.Clock => (135, 112),
        HomeWidgetKind.Agents => (208, 152), HomeWidgetKind.PcResources => (206, 152), HomeWidgetKind.Note => (174, 112),
        HomeWidgetKind.NaverMap => (230, 152), HomeWidgetKind.SmartThings => (216, 129), HomeWidgetKind.Media => (178, 112),
        HomeWidgetKind.Audio => (206, 152), HomeWidgetKind.Weather => (205, 152), HomeWidgetKind.Processes => (276, 192),
        HomeWidgetKind.Brightness => (220, 176), HomeWidgetKind.Batteries => (196, 152),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static int MinimumSpan(HomeWidgetKind kind, int cols, double width) =>
        Math.Clamp((int)Math.Ceiling((MinimumPixels(kind).Width + 8) * cols / width), MinimumWidth(kind), cols);

    internal static bool Fits(WidgetCell cell, HomeWidgetKind kind, bool wide) =>
        cell.X >= 0 && cell.Y >= 0 && cell.Width >= MinimumWidth(kind) && cell.Height >= MinimumHeight &&
        cell.X <= Columns(wide) - cell.Width && cell.Y <= MaxRows - cell.Height;

    internal readonly record struct Measurement(int Rows, double Information, int Height);

    internal static WidgetCell[] Arrange(HomeWidget[] widgets, bool wide, Func<int, int, int>? rows = null, double? availableWidth = null) =>
        Arrange(widgets, wide, allowOverflow: true, rows, availableWidth)!;

    internal static bool CanApply(HomeWidget[] widgets) => Arrange(widgets, wide: false, allowOverflow: false) is not null;

    private static WidgetCell[]? Arrange(HomeWidget[] widgets, bool wide, bool allowOverflow, Func<int, int, int>? rows = null,
        double? availableWidth = null)
    {
        var columns = Columns(wide);
        var slots = new WidgetCell?[widgets.Length];
        for (var index = 0; index < widgets.Length; index++)
        {
            var cell = wide ? widgets[index].WideCell : widgets[index].NarrowCell;
            if (cell is null || !Fits(cell, widgets[index].Kind, wide)) continue;
            if (availableWidth is { } width)
            {
                var minimum = MinimumSpan(widgets[index].Kind, columns, width);
                cell = cell with { Width = Math.Max(cell.Width, minimum), X = Math.Min(cell.X, columns - Math.Max(cell.Width, minimum)) };
            }
            if (rows is not null)
            {
                var height = cell.AutoHeight ? rows(index, cell.Width) : Math.Max(cell.Height, ManualRows(widgets[index].Kind));
                cell = cell with { Height = height };
                while (cell.Y + cell.Height <= MaxRows && slots.FirstOrDefault(other => other is not null && cell.Overlaps(other)) is { } obstacle)
                    cell = cell with { Y = obstacle.Y + obstacle.Height };
            }
            if (Fits(cell, widgets[index].Kind, wide) && !slots.Any(other => other is not null && cell.Overlaps(other)))
                slots[index] = cell;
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
            var automatic = rows is not null && (wide ? widget.WideCell : widget.NarrowCell)?.AutoHeight != false;
            if (automatic && !wide) width = columns;
            if (automatic && wide && !widget.FullWidth && widget.Size is null &&
                widget.Kind is HomeWidgetKind.Clock or HomeWidgetKind.Agenda or HomeWidgetKind.Weather) width = 2;
            if (availableWidth is { } current) width = Math.Max(width, MinimumSpan(widget.Kind, columns, current));
            if (automatic) height = rows!(index, width);
            else if (rows is not null) height = Math.Max(height, ManualRows(widget.Kind));
            for (var y = 0; y <= MaxRows - height && slots[index] is null; y++)
            for (var x = 0; x <= columns - width; x++)
            {
                var candidate = new WidgetCell(x, y, width, height, automatic);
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

    internal static WidgetCell Transform(WidgetCell start, bool wide, HomeWidgetKind kind, int edgeX, int edgeY, int dx, int dy,
        double? availableWidth = null)
    {
        var columns = Columns(wide);
        if (edgeX == 0 && edgeY == 0)
            return start with { X = Math.Clamp(start.X + dx, 0, columns - start.Width),
                Y = Math.Clamp(start.Y + dy, 0, MaxRows - start.Height) };
        var minimumWidth = availableWidth is { } width ? MinimumSpan(kind, columns, width) : MinimumWidth(kind);
        var minimumHeight = availableWidth is not null ? Math.Min(start.Height, ManualRows(kind)) : MinimumHeight;
        var left = edgeX < 0 ? Math.Clamp(start.X + dx, 0, start.X + start.Width - minimumWidth) : start.X;
        var right = edgeX > 0 ? Math.Clamp(start.X + start.Width + dx, left + minimumWidth, columns) : start.X + start.Width;
        var top = edgeY < 0 ? Math.Clamp(start.Y + dy, 0, start.Y + start.Height - minimumHeight) : start.Y;
        var bottom = edgeY > 0 ? Math.Clamp(start.Y + start.Height + dy, top + minimumHeight, MaxRows) : start.Y + start.Height;
        return new(left, top, right - left, bottom - top, start.AutoHeight && bottom - top == start.Height);
    }

    private static int ManualRows(HomeWidgetKind kind) => (MinimumPixels(kind).Height + 8 + RowPitch - 1) / RowPitch;

    internal static WidgetCell[]? Recommend(HomeWidget[] widgets, bool wide, WidgetCell[] original, Func<int, int, Measurement> measure,
        double availableWidth)
    {
        var columns = Columns(wide);
        var order = Enumerable.Range(0, widgets.Length).OrderBy(i => original[i].Y).ThenBy(i => original[i].X).ToArray();
        List<(WidgetCell[] Cells, int Bottom, int Area, int Floor, double Penalty, double Score)> candidates =
            [(new WidgetCell[widgets.Length], 0, 0, 0, 0, 0)];
        for (var position = 0; position < order.Length; position++)
        {
            var index = order[position];
            var widget = widgets[index];
            var reference = original[index];
            var fixedWidth = !wide || widget.FullWidth || widget.Size == WidgetSize.Large ||
                widget.Kind is HomeWidgetKind.Processes or HomeWidgetKind.NaverMap or HomeWidgetKind.SmartThings;
            var minimum = fixedWidth ? columns : MinimumSpan(widget.Kind, columns, availableWidth);
            var preferred = Math.Max(minimum, widget.Kind is HomeWidgetKind.Agenda or HomeWidgetKind.Clock or HomeWidgetKind.Weather ? 2 : 3);
            var previous = order.Take(position).ToArray();
            var nearby = previous.Where(i => Math.Abs(reference.Y - original[i].Y) <= 2 ||
                Beside(reference, original[i]) &&
                Math.Min(reference.Y + reference.Height, original[i].Y + original[i].Height) -
                Math.Max(reference.Y, original[i].Y) >= Math.Min(reference.Height, original[i].Height) / 2d).ToArray();
            var above = previous.Where(i => !nearby.Contains(i) && original[i].Y + original[i].Height + 2 < reference.Y).ToArray();
            var shapes = Enumerable.Range(minimum, columns - minimum + 1).Select(width => (Width: width, Fit: measure(index, width))).ToArray();
            var next = new List<(WidgetCell[] Cells, int Bottom, int Area, int Floor, double Penalty, double Score)>();
            foreach (var candidate in candidates)
            {
                var occupied = candidate.Cells.OfType<WidgetCell>().ToArray();
                var floor = above.Select(i => candidate.Cells[i].Y).Append(candidate.Floor).Max();
                foreach (var (width, fit) in shapes)
                {
                    var row = floor;
                    for (; row + fit.Rows <= MaxRows; row++)
                        if (Enumerable.Range(0, columns - width + 1).Any(x => !occupied.Any(new WidgetCell(x, row, width, fit.Rows).Overlaps))) break;
                    if (row + fit.Rows > MaxRows) continue;
                    var rows = nearby.Select(i => candidate.Cells[i].Y).Where(y => y >= floor && Math.Abs(y - row) <= 2)
                        .Append(row).Distinct();
                    foreach (var y in rows)
                    for (var x = 0; x <= columns - width; x++)
                    {
                        var cell = new WidgetCell(x, y, width, fit.Rows, AutoHeight: true);
                        if (y + fit.Rows > MaxRows || occupied.Any(cell.Overlaps)) continue;
                        var alignment = nearby.Sum(i =>
                        {
                            var peer = candidate.Cells[i];
                            if (!Beside(reference, original[i]) || !Beside(cell, peer)) return 0;
                            var swapped = (original[i].X < reference.X) != (peer.X < x);
                            return (swapped ? 2 : 0) + Math.Min(2, Math.Abs(y - peer.Y));
                        });
                        var penalty = candidate.Penalty + .65 * y + .22 * Math.Abs(x - reference.X)
                            + .35 * Math.Abs(width - preferred) + alignment - fit.Information;
                        var bottom = Math.Max(candidate.Bottom, y + fit.Rows);
                        var area = candidate.Area + width * fit.Rows;
                        var score = 1.5 * bottom + .18 * (bottom * columns - area) + penalty;
                        var cells = (WidgetCell[])candidate.Cells.Clone();
                        cells[index] = cell;
                        next.Add((cells, bottom, area, reference.Width == columns || fixedWidth ? y + fit.Rows : candidate.Floor, penalty, score));
                    }
                }
            }
            if (next.Count == 0) return null;
            candidates = next.OrderBy(candidate => candidate.Score).Take(16).ToList();
        }
        return candidates[0].Cells;

        static bool Beside(WidgetCell first, WidgetCell second) =>
            first.X + first.Width <= second.X || second.X + second.Width <= first.X;
    }

    internal static WidgetSize Density(double width, double height, HomeWidgetKind? kind = null) =>
        width >= 304 && height >= 239 ? WidgetSize.Large :
        width >= 224 && height >= (kind == HomeWidgetKind.Weather ? 175 : 151) ? WidgetSize.Medium : WidgetSize.Small;
}
