using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace DayBox;

internal partial class ProductPanel
{
    private static string NoteName(int number) => $"스티커 메모 {number}";

    private Border StickyNoteCard(Guid? tabId, HomeWidget note, string name)
    {
        var content = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);
        header.Children.Add(buttons);
        var title = DayBoxIcons.Label(name, DayBoxIcons.Edit);
        title.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, 16.0);
        title.SetValue(System.Windows.Documents.TextElement.FontWeightProperty, FontWeights.Bold);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);
        content.Children.Add(header);
        var preview = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(note.NoteText) ? "편집을 눌러 메모를 작성하세요." : note.NoteText,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = note.Size switch { WidgetSize.Small => 40, WidgetSize.Large => 160, _ => 76 }
        };
        preview.SetResourceReference(ForegroundProperty, "MutedBrush");
        content.Children.Add(preview);
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap };
        notice.SetResourceReference(ForegroundProperty, "ErrorBrush");
        content.Children.Add(notice);

        var edit = CommandButton("편집", $"{name} 편집", () => EditStickyNote(tabId, note, name));
        DayBoxIcons.SetButtonLabel(edit, "편집", DayBoxIcons.Edit);
        AutomationProperties.SetName(edit, $"{name} 편집");
        buttons.Children.Add(edit);
        buttons.Children.Add(CommandButton("삭제", $"{name} 삭제", () =>
        {
            if (ConfirmStickyNoteRemoval(name) && CalendarDialogs.TrySave(notice, () => ChangeStickyNote(tabId, note.NoteId!.Value, null)))
                RenderHome();
        }));

        var card = new Border { Child = content, VerticalAlignment = VerticalAlignment.Top };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private static bool ConfirmStickyNoteRemoval(string name) =>
        CalendarDialogs.Confirm("스티커 메모 삭제", $"‘{name}’를 삭제할까요?", "삭제");

    private void EditStickyNote(Guid? tabId, HomeWidget note, string name)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow($"{name} 편집", form, 450, null);
        var input = CalendarDialogs.Input(note.NoteText!, height: 170, multiline: true);
        input.Height = 170;
        CalendarDialogs.AddField(form, "메모 내용", input);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            if (CalendarDialogs.TrySave(error, () => ChangeStickyNote(tabId, note.NoteId!.Value, input.Text)))
                window.DialogResult = true;
        });
        window.ContentRendered += (_, _) => { window.Activate(); Keyboard.Focus(input); };
        if (window.ShowDialog() == true && HomePage.Visibility == Visibility.Visible) RenderHome();
    }

    private void ChangeStickyNote(Guid? tabId, Guid noteId, string? text)
    {
        var tab = userTabs.FirstOrDefault(item => item.Id == tabId);
        if (tabId is not null && tab is null) throw new InvalidOperationException("메모가 있는 탭을 찾을 수 없습니다.");
        var widgets = tab?.Widgets ?? homeWidgets;
        var index = Array.FindIndex(widgets, widget => widget.NoteId == noteId);
        if (index < 0) throw new InvalidOperationException("메모를 찾을 수 없습니다.");

        HomeWidget[] updated;
        if (text is null) updated = widgets.Where((_, position) => position != index).ToArray();
        else
        {
            if (widgets[index].NoteText == text) return;
            updated = (HomeWidget[])widgets.Clone();
            updated[index] = updated[index] with { NoteText = text };
        }
        if (tab is not null) SaveUserTabWidgets(tab, updated);
        else
        {
            store.SaveHomeWidgets(updated);
            homeWidgets = updated;
        }
    }
}
