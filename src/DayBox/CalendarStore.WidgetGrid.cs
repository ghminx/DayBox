using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace DayBox;

internal sealed record WidgetCell(int X, int Y, int Width, int Height,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AutoHeight = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AlignRow = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ManualWidth = false)
{
    internal bool Overlaps(WidgetCell other) =>
        X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
}

internal static class WidgetGrid
{
    internal const int MaxRows = 640;
    internal const int RowPitch = 40;
    internal const int AudioSideBySideWidth = 350;

    internal static int Columns(bool wide) => wide ? 6 : 3;
    internal static int MinimumWidth(HomeWidgetKind kind) => kind == HomeWidgetKind.Clock ? 1 : 2;
    internal const int MinimumHeight = 3;

    internal static (int Width, int Height) MinimumPixels(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.Agenda => (204, 112), HomeWidgetKind.Favorites => (196, 112), HomeWidgetKind.Clock => (135, 112),
        HomeWidgetKind.Agents => (208, 112), HomeWidgetKind.PcResources => (206, 152), HomeWidgetKind.Note => (188, 136), HomeWidgetKind.Network => (212, 152),
        HomeWidgetKind.Media => (178, 112), HomeWidgetKind.Checklist => (228, 152), HomeWidgetKind.Snippets => (224, 86),
        HomeWidgetKind.Audio => (206, 172), HomeWidgetKind.Weather => (205, 152), HomeWidgetKind.Processes => (276, 192),
        HomeWidgetKind.HomeAssistant => (248, 129), HomeWidgetKind.WakeOnLan => (208, 112),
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
        WidgetCell? SavedCell(int index) => wide ? widgets[index].WideCell : widgets[index].NarrowCell;
        var indices = Enumerable.Range(0, widgets.Length);
        var ordered = indices.OrderBy(i => SavedCell(i)?.Y ?? MaxRows).ThenBy(i => SavedCell(i)?.X ?? 0).ToArray();
        foreach (var index in ordered)
        {
            var cell = SavedCell(index);
            if (slots[index] is not null || cell is null || !Fits(cell, widgets[index].Kind, wide)) continue;
            if (cell is { AlignRow: true, AutoHeight: true } && rows is not null && PlaceAlignedRow(cell.Y)) continue;
            cell = cell with { AlignRow = false };
            if (availableWidth is { } width)
            {
                var minimum = MinimumSpan(widgets[index].Kind, columns, width);
                cell = cell with { Width = Math.Max(cell.Width, minimum), X = Math.Min(cell.X, columns - Math.Max(cell.Width, minimum)) };
            }
            if (rows is not null)
            {
                var height = cell.AutoHeight ? rows(index, cell.Width) :
                    Math.Max(cell.Height, ManualRows(widgets[index].Kind, CardWidth(availableWidth, columns, cell.Width)));
                cell = cell with { Height = height };
                while (cell.Y + cell.Height <= MaxRows && slots.FirstOrDefault(other => other is not null && cell.Overlaps(other)) is { } obstacle)
                    cell = cell with { Y = obstacle.Y + obstacle.Height };
            }
            if (Fits(cell, widgets[index].Kind, wide) && !slots.Any(other => other is not null && cell.Overlaps(other)))
                slots[index] = cell;
        }
        var order = indices;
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
            var width = widget.Kind is HomeWidgetKind.Processes or HomeWidgetKind.Brightness || widget.FullWidth ? columns :
                widget.Size == WidgetSize.Small ? MinimumWidth(widget.Kind) :
                widget.Kind == HomeWidgetKind.Clock ? 2 : 3;
            var height = widget.Size switch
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
            else if (rows is not null) height = Math.Max(height, ManualRows(widget.Kind, CardWidth(availableWidth, columns, width)));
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

        bool PlaceAlignedRow(int y)
        {
            var row = ordered.Select(index => (Index: index, Cell: SavedCell(index)))
                .Where(item => item.Cell is { AlignRow: true, AutoHeight: true } cell && cell.Y == y).ToArray();
            if (row.Length < 2) return false;
            var right = 0;
            var height = 0;
            foreach (var (index, saved) in row)
            {
                var cell = saved!;
                var kind = widgets[index].Kind;
                if (!Fits(cell, kind, wide) || cell.X < right ||
                    availableWidth is { } width && cell.Width < MinimumSpan(kind, columns, width)) return false;
                right = cell.X + cell.Width;
                height = Math.Max(height, rows!(index, cell.Width));
            }
            var placed = row.Select(item => item.Cell! with { Height = height }).ToArray();
            while (y + height <= MaxRows)
            {
                var obstacle = slots.Where(slot => slot is not null && placed.Any(cell => (cell with { Y = y }).Overlaps(slot)))
                    .Select(slot => slot!.Y + slot.Height).DefaultIfEmpty(0).Max();
                if (obstacle == 0)
                {
                    for (var i = 0; i < row.Length; i++) slots[row[i].Index] = placed[i] with { Y = y };
                    return true;
                }
                y = obstacle;
            }
            return false;
        }
    }

    internal static WidgetCell Transform(WidgetCell start, bool wide, HomeWidgetKind kind, int edgeX, int edgeY, int dx, int dy,
        double? availableWidth = null)
    {
        var columns = Columns(wide);
        if (edgeX == 0 && edgeY == 0)
            return start with { X = Math.Clamp(start.X + dx, 0, columns - start.Width),
                Y = Math.Clamp(start.Y + dy, 0, MaxRows - start.Height) };
        var minimumWidth = availableWidth is { } width ? MinimumSpan(kind, columns, width) : MinimumWidth(kind);
        var left = edgeX < 0 ? Math.Clamp(start.X + dx, 0, start.X + start.Width - minimumWidth) : start.X;
        var right = edgeX > 0 ? Math.Clamp(start.X + start.Width + dx, left + minimumWidth, columns) : start.X + start.Width;
        var requiredRows = ManualRows(kind, CardWidth(availableWidth, columns, right - left));
        var minimumHeight = availableWidth is null ? MinimumHeight : kind == HomeWidgetKind.Audio ? requiredRows : Math.Min(start.Height, requiredRows);
        var top = edgeY < 0 && dy != 0 ? Math.Clamp(start.Y + dy, 0, Math.Max(0, start.Y + start.Height - minimumHeight)) : start.Y;
        var bottom = edgeY > 0 && dy != 0 ? Math.Clamp(start.Y + start.Height + dy, Math.Min(top + minimumHeight, MaxRows), MaxRows) : start.Y + start.Height;
        return new(left, top, right - left, bottom - top, start.AutoHeight && bottom - top == start.Height,
            ManualWidth: start.ManualWidth);
    }

    private static double CardWidth(double? availableWidth, int columns, int span) => availableWidth.GetValueOrDefault() * span / columns - 8;

    internal static int ManualRows(HomeWidgetKind kind, double cardWidth)
    {
        var height = MinimumHeightAtWidth(kind, cardWidth);
        return (height + 8 + RowPitch - 1) / RowPitch;
    }

    internal static int MinimumHeightAtWidth(HomeWidgetKind kind, double cardWidth) =>
        kind == HomeWidgetKind.Audio && cardWidth >= AudioSideBySideWidth ? 96 : MinimumPixels(kind).Height;

    internal static WidgetCell[]? PreviewEdit(WidgetCell[] displayed, int index, WidgetCell next, bool resize)
    {
        var start = displayed[index];
        var insertingAbove = !resize && next.Y < start.Y;
        var expandingDown = resize && !next.AutoHeight && next.Y == start.Y && next.Height > start.Height;
        var order = Enumerable.Range(0, displayed.Length).Where(position => position != index)
            .OrderBy(position => displayed[position].Y).ToArray();
        if (insertingAbove)
        {
            foreach (var position in order.Reverse())
            {
                var slot = displayed[position];
                if (slot.Y < next.Y && next.Overlaps(slot)) next = next with { Y = slot.Y };
            }
        }
        var moved = (WidgetCell[])displayed.Clone();
        moved[index] = next;
        var placed = new List<WidgetCell> { next };
        foreach (var position in order)
        {
            var original = displayed[position];
            var cell = original;
            while (placed.FirstOrDefault(cell.Overlaps) is { } obstacle)
            {
                if (!insertingAbove && (!expandingDown || original.Y < start.Y + start.Height)) return null;
                cell = cell with { Y = obstacle.Y + obstacle.Height };
                if (cell.Y + cell.Height > MaxRows) return null;
            }
            moved[position] = cell;
            placed.Add(cell);
        }
        return moved;
    }

    internal static HomeWidget[] ApplyEdit(HomeWidget[] widgets, WidgetCell[] displayed, int index, WidgetCell before, WidgetCell after,
        bool wide, bool resize)
    {
        if (PreviewEdit(displayed, index, after, resize) is not { } positions) return widgets;
        after = positions[index];
        var edited = (HomeWidget[])widgets.Clone();
        var saved = (wide ? widgets[index].WideCell : widgets[index].NarrowCell) ?? after;
        var changes = saved with
        {
            X = before.X != after.X ? after.X : saved.X,
            Y = before.Y != after.Y ? after.Y : saved.Y,
            Width = before.Width != after.Width ? after.Width : saved.Width,
            Height = !after.AutoHeight && before.Height != after.Height ? after.Height : saved.Height,
            AutoHeight = after.AutoHeight,
            ManualWidth = before.Width != after.Width || after.ManualWidth,
            AlignRow = false
        };
        changes = changes with { X = Math.Min(changes.X, Columns(wide) - changes.Width), Y = Math.Min(changes.Y, MaxRows - changes.Height) };
        SaveCell(index, changes);
        for (var position = 0; position < positions.Length; position++)
        {
            if (position == index || positions[position].Y == displayed[position].Y) continue;
            var original = (wide ? widgets[position].WideCell : widgets[position].NarrowCell) ?? displayed[position];
            var y = positions[position].Y;
            SaveCell(position, original with { Y = y, Height = Math.Min(original.Height, MaxRows - y) });
        }
        if (!resize || after.Height >= before.Height || after.Y + after.Height >= before.Y + before.Height) return edited;

        var slots = (WidgetCell[])displayed.Clone();
        slots[index] = after;
        foreach (var position in Enumerable.Range(0, slots.Length).OrderBy(i => slots[i].Y))
        {
            var cell = slots[position];
            if (position == index || cell.Y < before.Y + before.Height ||
                cell.X >= before.X + before.Width || cell.X + cell.Width <= before.X) continue;
            var y = slots.Where(other => other.Y + other.Height <= cell.Y && other.X < cell.X + cell.Width &&
                cell.X < other.X + other.Width).Select(other => other.Y + other.Height).Append(before.Y).Max();
            if (y == cell.Y) continue;
            slots[position] = cell with { Y = y };
            var original = wide ? widgets[position].WideCell : widgets[position].NarrowCell;
            if (original is not null) SaveCell(position, original with { Y = y });
        }
        return edited;

        void SaveCell(int position, WidgetCell cell)
        {
            if (!Fits(cell, widgets[position].Kind, wide)) return;
            edited[position] = wide ? edited[position] with { WideCell = cell } : edited[position] with { NarrowCell = cell };
        }
    }

    private readonly record struct RecommendationShape(int Width, int Height, double Cost, WidgetCell? Saved);
    private sealed record RecommendationRow(double Cost, int Rows, int Height, int Next, RecommendationShape[] Shapes);

    internal static WidgetCell[]? Recommend(HomeWidget[] widgets, bool wide, WidgetCell[] original, Func<int, int, Measurement> measure,
        double availableWidth)
    {
        var columns = Columns(wide);
        var order = Enumerable.Range(0, widgets.Length).OrderBy(i => original[i].Y).ThenBy(i => original[i].X).ToArray();
        var rowBreaks = new double[order.Length + 1];
        for (var i = 1; i < order.Length; i++)
        {
            var previous = original[order[i - 1]];
            var current = original[order[i]];
            if (current.Y - previous.Y <= 2 &&
                (previous.X + previous.Width <= current.X || current.X + current.Width <= previous.X))
                rowBreaks[i] = 4;
        }

        var options = order.Select(index =>
        {
            var widget = widgets[index];
            var saved = wide ? widget.WideCell : widget.NarrowCell;
            if (saved is { AutoHeight: false })
                return new[] { new RecommendationShape(original[index].Width, original[index].Height, 0, saved) };
            var fixedWidth = !wide || widget.FullWidth || widget.Size == WidgetSize.Large ||
                widget.Kind == HomeWidgetKind.Processes;
            var minimum = MinimumSpan(widget.Kind, columns, availableWidth);
            var compact = widget.Kind == HomeWidgetKind.Clock || widget.Kind == HomeWidgetKind.Note && (widget.NoteText?.Length ?? 0) < 80;
            var preferred = Math.Max(minimum, compact || widget.Kind is HomeWidgetKind.Agenda or HomeWidgetKind.Weather ? 2 : 3);
            var first = saved?.ManualWidth == true ? original[index].Width : fixedWidth ? columns : minimum;
            var last = saved?.ManualWidth == true ? first : columns;
            return Enumerable.Range(first, last - first + 1).Select(width =>
            {
                var fit = measure(index, width);
                var widthCost = .45 * Math.Abs(width - preferred) + (compact ? .95 * Math.Max(0, width - preferred) : 0);
                return new RecommendationShape(width, fit.Rows, widthCost - .7 * fit.Information, saved);
            }).ToArray();
        }).ToArray();

        var best = new RecommendationRow?[order.Length + 1];
        best[order.Length] = new(0, 0, 0, order.Length, []);
        for (var start = order.Length - 1; start >= 0; start--)
        {
            var row = new List<RecommendationShape>();
            TryRow(start, 0, 0, 0, 0);

            void TryRow(int next, int used, int height, int area, double cost)
            {
                if (row.Count > 0 && best[next] is { } tail && height + tail.Rows <= MaxRows)
                {
                    var padding = used * height - area;
                    var score = 1.65 * height + .32 * (columns - used) * height + .22 * padding + cost + tail.Cost + rowBreaks[next];
                    if (best[start] is not { } previous || score < previous.Cost - 1e-8)
                        best[start] = new(score, height + tail.Rows, height, next, row.ToArray());
                }
                if (next == order.Length || used == columns) return;
                foreach (var shape in options[next])
                {
                    if (used + shape.Width > columns) continue;
                    row.Add(shape);
                    TryRow(next + 1, used + shape.Width, Math.Max(height, shape.Height), area + shape.Width * shape.Height, cost + shape.Cost);
                    row.RemoveAt(row.Count - 1);
                }
            }
        }

        if (best[0] is null) return null;
        var cells = new WidgetCell[widgets.Length];
        for (int start = 0, y = 0; start < order.Length;)
        {
            var row = best[start]!;
            var alignRow = row.Shapes.Length > 1 && row.Shapes.All(shape => shape.Saved is not { AutoHeight: false });
            var x = 0;
            for (var i = 0; i < row.Shapes.Length; i++)
            {
                var shape = row.Shapes[i];
                var saved = shape.Saved;
                cells[order[start + i]] = saved is { AutoHeight: false } ? saved with { X = x, Y = y, AlignRow = false } :
                    new(x, y, saved?.ManualWidth == true ? saved.Width : shape.Width, alignRow ? row.Height : shape.Height,
                        AutoHeight: true, AlignRow: alignRow, ManualWidth: saved?.ManualWidth == true);
                x += shape.Width;
            }
            y += row.Height;
            start = row.Next;
        }
        return cells;
    }

    internal static WidgetSize Density(double width, double height, HomeWidgetKind? kind = null)
    {
        if (kind == HomeWidgetKind.Agenda)
            return height switch { >= 152 => WidgetSize.Large, >= 132 => WidgetSize.Medium, _ => WidgetSize.Small };
        return width >= 304 && height >= 239 ? WidgetSize.Large :
            width >= 224 && height >= (kind == HomeWidgetKind.Weather ? 175 : 151) ? WidgetSize.Medium : WidgetSize.Small;
    }
}
