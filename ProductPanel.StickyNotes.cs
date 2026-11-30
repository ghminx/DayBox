using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DayBox;

internal partial class ProductPanel
{
    private static string NoteName(int number) => $"스티커 메모 {number}";

    private Border StickyNoteCard(Guid tabId, HomeWidget note, string name)
    {
        var content = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);
        header.Children.Add(buttons);
        header.Children.Add(new TextBlock
        {
            Text = name, FontWeight = FontWeights.Bold, FontSize = 16, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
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

        buttons.Children.Add(CommandButton("편집", $"{name} 편집", () => EditStickyNote(tabId, note, name)));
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
        MessageBox.Show($"‘{name}’를 삭제할까요?", "DayBox · 스티커 메모 삭제", MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void EditStickyNote(Guid tabId, HomeWidget note, string name)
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

    private void ChangeStickyNote(Guid tabId, Guid noteId, string? text)
    {
        var tab = userTabs.FirstOrDefault(item => item.Id == tabId);
        var index = tab is null ? -1 : Array.FindIndex(tab.Widgets, widget => widget.NoteId == noteId);
        if (tab is null || index < 0) throw new InvalidOperationException("메모를 찾을 수 없습니다.");

        if (text is null)
        {
            SaveUserTabWidgets(tab, tab.Widgets.Where((_, position) => position != index).ToArray());
            return;
        }
        if (tab.Widgets[index].NoteText == text) return;

        var updated = (HomeWidget[])tab.Widgets.Clone();
        updated[index] = updated[index] with { NoteText = text };
        SaveUserTabWidgets(tab, updated);
    }
}
