using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace DayBox;

internal partial class ProductPanel
{
    private static string NoteName(int number) => $"스티커 메모 {number}";

    private Border StickyNoteCard(Guid? tabId, HomeWidget note, string name)
    {
        var content = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        DockPanel.SetDock(header, Dock.Top);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);
        header.Children.Add(buttons);
        var title = DayBoxIcons.WidgetLabel(name, DayBoxIcons.Edit, HomeWidgetKind.Note);
        header.Children.Add(title);
        content.Children.Add(header);
        var preview = new FlowDocumentScrollViewer
        {
            Document = note.NoteFormat is null && string.IsNullOrWhiteSpace(note.NoteText)
                ? StickyNoteDocument.Create("편집을 눌러 메모를 작성하세요.", null)
                : StickyNoteDocument.Create(note.NoteText!, note.NoteFormat),
            IsSelectionEnabled = false, Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        preview.SetResourceReference(ForegroundProperty, "MutedBrush");
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap };
        notice.SetResourceReference(ForegroundProperty, "ErrorBrush");
        DockPanel.SetDock(notice, Dock.Bottom);
        content.Children.Add(notice);
        var body = new Border { BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(7, 0, 0, 0),
            Child = preview };
        body.SetResourceReference(Border.BorderBrushProperty, "WidgetAmberBrush");
        content.Children.Add(body);

        var edit = CommandButton("편집", $"{name} 편집", () => EditStickyNote(tabId, note, name));
        edit.Content = DayBoxIcons.Draw(DayBoxIcons.Edit, 13);
        var remove = CommandButton("삭제", $"{name} 삭제", () =>
        {
            if (ConfirmStickyNoteRemoval(name) && CalendarDialogs.TrySave(notice, () => ChangeStickyNote(tabId, note.NoteId!.Value, null)))
                RenderHome();
        });
        remove.Content = DayBoxIcons.Draw(DayBoxIcons.Close, 13);
        foreach (var button in new[] { edit, remove })
        {
            button.Padding = new Thickness(0);
            button.Width = button.MinHeight = 25;
            button.ToolTip = AutomationProperties.GetName(button);
            buttons.Children.Add(button);
        }

        var card = new Border { Child = content, Padding = new Thickness(10) };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private static bool ConfirmStickyNoteRemoval(string name) =>
        CalendarDialogs.Confirm("스티커 메모 삭제", $"‘{name}’를 삭제할까요?", "삭제");

    private void EditStickyNote(Guid? tabId, HomeWidget note, string name)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow($"{name} 편집", form, 450, null);
        var input = new RichTextBox(StickyNoteDocument.Create(note.NoteText!, note.NoteFormat))
        {
            Height = 170, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            AllowDrop = false
        };
        DataObject.AddPastingHandler(input, (_, args) =>
        {
            if (args.SourceDataObject.GetDataPresent(DataFormats.UnicodeText))
                args.FormatToApply = DataFormats.UnicodeText;
            else args.CancelCommand();
        });
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        void AddFormat(string label, object icon, Action apply)
        {
            var button = CommandButton(label, label, () =>
            {
                input.Focus();
                apply();
            });
            button.Content = icon;
            button.ToolTip = label;
            button.Margin = new Thickness(0, 0, 5, 0);
            button.Width = 34;
            button.Padding = new Thickness(0);
            toolbar.Children.Add(button);
        }
        AddFormat("굵게", new TextBlock { Text = "B", FontWeight = FontWeights.Bold },
            () => EditingCommands.ToggleBold.Execute(null, input));
        AddFormat("취소선", new TextBlock { Text = "ab", TextDecorations = TextDecorations.Strikethrough }, () =>
        {
            var remove = StickyNoteDocument.HasStrike(input.Selection.GetPropertyValue(Inline.TextDecorationsProperty));
            input.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty,
                remove ? new TextDecorationCollection() : TextDecorations.Strikethrough);
        });
        AddFormat("글머리표", DayBoxIcons.Draw(DayBoxIcons.List, 16),
            () => EditingCommands.ToggleBullets.Execute(null, input));
        form.Children.Add(toolbar);
        CalendarDialogs.AddField(form, "메모 내용", input);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            if (CalendarDialogs.TrySave(error, () =>
            {
                var (text, format) = StickyNoteDocument.Read(input.Document);
                ChangeStickyNote(tabId, note.NoteId!.Value, text, format);
            }))
                window.DialogResult = true;
        });
        window.ContentRendered += (_, _) => { window.Activate(); Keyboard.Focus(input); };
        if (window.ShowDialog() == true && HomePage.Visibility == Visibility.Visible) RenderHome();
    }

    private void ChangeStickyNote(Guid? tabId, Guid noteId, string? text, StickyNoteFormat? format = null)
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
            var existing = widgets[index];
            if (existing.NoteText!.ReplaceLineEndings("\n") == text &&
                (existing.NoteFormat is null ? format is null : format is not null &&
                    existing.NoteFormat.Marks.SequenceEqual(format.Marks) &&
                    existing.NoteFormat.Bullets.SequenceEqual(format.Bullets))) return;
            updated = (HomeWidget[])widgets.Clone();
            updated[index] = existing with { NoteText = text, NoteFormat = format };
        }
        if (tab is not null) SaveUserTabWidgets(tab, updated);
        else
        {
            store.SaveHomeWidgets(updated);
            homeWidgets = updated;
        }
    }
}
