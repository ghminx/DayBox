using System.Text.Json;
using DayBox;

internal static class WidgetLayoutRegressions
{
    internal static void Verify(string folder)
    {
        var manual = new HomeWidget(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "메모",
            WideCell: new(0, 0, 3, 8), NarrowCell: new(0, 0, 3, 5));
        var auto = new HomeWidget(HomeWidgetKind.Clock, WideCell: new(3, 0, 2, 3, AutoHeight: true));
        HomeWidget[] pair = [manual, auto];
        var before = WidgetGrid.Arrange(pair, true, (_, _) => 3, 1000);
        pair = WidgetGrid.ApplyEdit(pair, before, 1, before[1], before[1] with { Width = 3 }, true, true);
        var proposed = WidgetGrid.Recommend(pair, true, WidgetGrid.Arrange(pair, true, (_, _) => 3, 1000),
            (_, _) => new(3, 0, 112), 1000)!;
        if (proposed[0] is not { Width: 3, Height: 8, AutoHeight: false } ||
            proposed[1] is not { Width: 3, Height: 3, AutoHeight: true })
            throw new InvalidOperationException($"추천 배치가 수동 크기를 변경함: {proposed[0]}, {proposed[1]}");
        pair[0] = pair[0] with { WideCell = proposed[0] };
        pair[1] = pair[1] with { WideCell = proposed[1] };
        var manualDb = Path.Combine(folder, "widget-recommend-manual.db");
        using (var store = new CalendarStore(manualDb)) store.SaveHomeWidgets(pair);
        using (var store = new CalendarStore(manualDb))
            if (!store.ReadHomeWidgets().SequenceEqual(pair))
                throw new InvalidOperationException("추천 배치 재실행 후 수동 크기나 다른 폭 구간이 변경됨");
        Console.WriteLine("PASS 추천 배치의 수동 크기와 폭별 저장 복원");

        using var cases = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "widget-layout-regressions.json")));
        var projection = cases.RootElement.GetProperty("projection");
        var widgets = ReadWidgets(projection);
        var index = Number(projection, "index");
        var width = Number(projection, "width");
        var projected = WidgetGrid.Arrange(widgets, true, (_, _) => 3, width);
        var moved = WidgetGrid.Transform(projected[index], true, widgets[index].Kind, 0, 0, 0, Number(projection, "move"), width);
        var edited = WidgetGrid.ApplyEdit(widgets, projected, index, projected[index], moved, wide: true, resize: false);
        var db = Path.Combine(folder, "widget-gesture.db");
        using (var store = new CalendarStore(db)) store.SaveHomeWidgets(edited);
        using var reopened = new CalendarStore(db);
        var restored = reopened.ReadHomeWidgets();
        var expanded = WidgetGrid.Arrange(restored, true, (_, _) => 3, Number(projection, "expandedWidth"));
        if (projected[0].Width != 2 || expanded[0].Width != 1 || restored[0] != widgets[0] ||
            restored[index].NarrowCell != widgets[index].NarrowCell || restored[index].WideCell?.Y != moved.Y)
            throw new InvalidOperationException("창 축소 중 다른 카드 편집이 저장 배치를 덮어씀");
        Console.WriteLine("PASS 위젯 편집 적용과 재실행 후 임시 너비 및 반대 폭 구간 보존");

        var growth = cases.RootElement.GetProperty("growth");
        var heights = growth.GetProperty("rows").EnumerateArray().Select(row => row.GetInt32()).ToArray();
        var expected = growth.GetProperty("expectedY").EnumerateArray().Select(row => row.GetInt32());
        var grown = WidgetGrid.Arrange(ReadWidgets(growth), true, (i, _) => heights[i], Number(growth, "width"));
        if (!grown.Select(cell => cell.Y).SequenceEqual(expected) || grown[0].Overlaps(grown[1]))
            throw new InvalidOperationException("자동 높이가 증가할 때 카드의 위아래 순서가 뒤집힘");
        Console.WriteLine("PASS 자동 높이가 증가해도 저장 좌표의 위아래 순서 유지");

        var lift = cases.RootElement.GetProperty("lift");
        widgets = ReadWidgets(lift);
        index = Number(lift, "index");
        width = Number(lift, "width");
        var displayed = WidgetGrid.Arrange(widgets, true, (_, _) => 3, width);
        var start = displayed[index];
        moved = WidgetGrid.Transform(start, true, widgets[index].Kind, 0, 0, 0, Number(lift, "move"), width);
        var resized = WidgetGrid.Transform(start, true, widgets[index].Kind, 0, 1, 0, Number(lift, "shrink"), width);
        var afterMove = WidgetGrid.ApplyEdit(widgets, displayed, index, start, moved, wide: true, resize: false);
        var afterResize = WidgetGrid.ApplyEdit(widgets, displayed, index, start, resized, wide: true, resize: true);
        if (afterMove[1] != widgets[1] ||
            afterResize[1].WideCell != widgets[1].WideCell! with { Y = Number(lift, "expectedFollowerY") })
            throw new InvalidOperationException("이동 또는 높이 축소 시 아래 카드의 저장 좌표가 올바르게 갱신되지 않음");
        Console.WriteLine("PASS 위젯 이동 시 기존 간격 유지 및 높이 축소 시 아래 카드 당기기");

        HomeWidget[] stack =
        [
            new(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "", WideCell: new(0, 0, 3, 4)),
            new(HomeWidgetKind.Clock, WideCell: new(0, 5, 3, 3), NarrowCell: new(0, 12, 3, 3)),
            new(HomeWidgetKind.Agenda, WideCell: new(0, 8, 3, 3)),
            new(HomeWidgetKind.Favorites, WideCell: new(3, 5, 3, 3))
        ];
        var baseSlots = WidgetGrid.Arrange(stack, wide: true);
        var stretched = baseSlots[0] with { Height = 7 };
        int[] pushedRows = [0, 7, 10, 5];
        var pushPreview = WidgetGrid.PreviewEdit(baseSlots, 0, stretched, resize: true);
        if (pushPreview is null || !pushPreview.Select(cell => cell.Y).SequenceEqual(pushedRows) ||
            WidgetGrid.PreviewEdit(baseSlots, 0, stretched, resize: false) is not null ||
            WidgetGrid.PreviewEdit(baseSlots, 0, stretched with { Height = WidgetGrid.MaxRows - 1 }, resize: true) is not null)
            throw new InvalidOperationException("위젯 높이 확대 시 아래 카드 이동 또는 배치 한계가 잘못됨");
        var pushed = WidgetGrid.ApplyEdit(stack, baseSlots, 0, baseSlots[0], stretched, wide: true, resize: true);
        var pushedDb = Path.Combine(folder, "widget-push-down.db");
        using (var store = new CalendarStore(pushedDb)) store.SaveHomeWidgets(pushed);
        using (var store = new CalendarStore(pushedDb))
        {
            var savedStack = store.ReadHomeWidgets();
            if (!WidgetGrid.Arrange(savedStack, wide: true).SequenceEqual(pushPreview) || savedStack[1].NarrowCell != stack[1].NarrowCell)
                throw new InvalidOperationException("아래로 밀린 위젯의 배치가 재실행 후 달라짐");
        }
        Console.WriteLine("PASS 아래로 늘린 위젯과 연쇄 이동 배치 저장·복원");

        var insert = cases.RootElement.GetProperty("insertAbove");
        widgets = ReadWidgets(insert);
        index = Number(insert, "index");
        displayed = WidgetGrid.Arrange(widgets, wide: true);
        start = displayed[index];
        var target = start with { Y = Number(insert, "dropY") };
        var inserted = WidgetGrid.PreviewEdit(displayed, index, target, resize: false);
        var insertedRows = insert.GetProperty("expectedY").EnumerateArray().Select(row => row.GetInt32());
        if (inserted is null || !inserted.Select(cell => cell.Y).SequenceEqual(insertedRows) ||
            WidgetGrid.PreviewEdit(displayed, index, target, resize: true) is not null ||
            WidgetGrid.PreviewEdit(displayed, index, target with { Height = WidgetGrid.MaxRows - 2 }, resize: false) is not null ||
            !WidgetGrid.Arrange(widgets, wide: true).SequenceEqual(displayed))
            throw new InvalidOperationException("위쪽 삽입 미리보기, 원본 배치 또는 배치 한계가 올바르지 않음");
        var insertedWidgets = WidgetGrid.ApplyEdit(widgets, displayed, index, start, target, wide: true, resize: false);
        var insertDb = Path.Combine(folder, "widget-insert-above.db");
        using (var store = new CalendarStore(insertDb)) store.SaveHomeWidgets(insertedWidgets);
        using (var store = new CalendarStore(insertDb))
        {
            var savedStack = store.ReadHomeWidgets();
            if (!WidgetGrid.Arrange(savedStack, wide: true).SequenceEqual(inserted) ||
                !savedStack.Select(widget => widget.NarrowCell).SequenceEqual(widgets.Select(widget => widget.NarrowCell)) ||
                savedStack[3] != widgets[3])
                throw new InvalidOperationException("위쪽에 끼워 넣은 위젯의 순서나 다른 열·폭 구간이 재실행 후 달라짐");
        }
        Console.WriteLine("PASS 위로 옮긴 위젯이 겹치는 카드만 아래로 밀고 배치 취소·저장·재실행 유지");

        HomeWidget[] audio = [new(HomeWidgetKind.Audio, WideCell: new(0, 0, 3, 3))];
        var stacked = WidgetGrid.Arrange(audio, true, (_, _) => 3, 714);
        var sideBySide = WidgetGrid.Arrange(audio, true, (_, _) => 3, 716);
        if (stacked[0].Height != 5 || sideBySide[0].Height != 3 || audio[0].WideCell?.Height != 3)
            throw new InvalidOperationException("오디오의 폭별 최소 높이 또는 원래 저장 높이 보존 실패");
        Console.WriteLine("PASS 오디오 최소 높이가 배치 폭에 맞춰 바뀌고 원래 저장 높이는 유지됨");

        var recommendation = cases.RootElement.GetProperty("recommendation");
        widgets = ReadWidgets(recommendation);
        width = Number(recommendation, "width");
        var rowHeights = recommendation.GetProperty("rows").EnumerateArray().Select(row => row.GetInt32()).ToArray();
        WidgetGrid.Measurement Fit(int i, int _) => new(rowHeights[i], 0, rowHeights[i] * WidgetGrid.RowPitch - 8);
        var original = WidgetGrid.Arrange(widgets, wide: true);
        var packed = WidgetGrid.Recommend(widgets, true, original, Fit, width)!;
        if (packed.Any(cell => !cell.AlignRow || cell.Y != 0 || cell.Height != 4) || packed.Sum(cell => cell.Width) != 6)
            throw new InvalidOperationException("추천 배치가 어긋난 이웃을 같은 아랫선으로 정리하지 못함");
        var recommended = widgets.Select((widget, i) => widget with { WideCell = packed[i] }).ToArray();
        var preview = WidgetGrid.Arrange(recommended, true, (i, span) => Fit(i, span).Rows, width);
        if (!preview.SequenceEqual(packed) || !WidgetGrid.Recommend(recommended, true, preview, Fit, width)!.SequenceEqual(packed))
            throw new InvalidOperationException("같은 패널에서 추천 결과가 적용 후 달라짐");
        rowHeights = recommendation.GetProperty("growthRows").EnumerateArray().Select(row => row.GetInt32()).ToArray();
        var aligned = WidgetGrid.Arrange(recommended, true, (i, span) => Fit(i, span).Rows, width);
        var detached = WidgetGrid.ApplyEdit(recommended, aligned, 0, aligned[0], aligned[0] with { Height = 7, AutoHeight = false },
            wide: true, resize: true);
        if (aligned.Any(cell => cell.Y != 0 || cell.Height != 6) || recommended.Any(widget => widget.WideCell?.Height != 4) ||
            detached[0].WideCell?.AlignRow != false || detached.Skip(1).Any(widget => widget.WideCell?.AlignRow != true))
            throw new InvalidOperationException("추천 줄의 자동 높이 또는 개별 수동 편집 유지 실패");
        Console.WriteLine("PASS 추천 줄의 아랫선 정렬과 반복 적용, 콘텐츠 높이 변경, 개별 수동 편집");
    }

    private static HomeWidget[] ReadWidgets(JsonElement fixture) =>
        fixture.GetProperty("widgets").EnumerateArray().Select(widget =>
        {
            var slots = widget.GetProperty("slots");
            var kind = Enum.Parse<HomeWidgetKind>(widget.GetProperty("key").GetString()!, ignoreCase: true);
            var text = widget.TryGetProperty("text", out var content) ? content.GetString() : null;
            return new HomeWidget(kind, NoteId: kind == HomeWidgetKind.Note ? Guid.NewGuid() : null,
                NoteText: text, WideCell: ReadCell(slots, "wide"), NarrowCell: ReadCell(slots, "narrow"));
        }).ToArray();

    private static WidgetCell? ReadCell(JsonElement slots, string name) =>
        slots.TryGetProperty(name, out var cell) ? new(Number(cell, "x"), Number(cell, "y"), Number(cell, "w"), Number(cell, "h"),
            cell.TryGetProperty("autoHeight", out var automatic) && automatic.GetBoolean()) : null;

    private static int Number(JsonElement element, string key) => element.GetProperty(key).GetInt32();
}
