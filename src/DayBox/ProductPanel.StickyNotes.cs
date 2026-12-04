using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private readonly Dictionary<(Guid? Tab, Guid Note), (string Text, StickyNoteFormat? Format)> unsavedStickyNotes = [];
    private (Border Card, Action Save)? activeStickyNote;

    private void InitializeStickyNotes()
    {
        AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) =>
        {
            if (activeStickyNote is not { } active || active.Card.IsMouseOver) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (activeStickyNote?.Card == active.Card) FinishStickyNoteEdit();
            });
        }), handledEventsToo: true);
        Unloaded += (_, _) => FinishStickyNoteEdit();
        Dispatcher.ShutdownStarted += (_, _) => FinishStickyNoteEdit();
    }

    private void FinishStickyNoteEdit()
    {
        if (activeStickyNote is not { } active) return;
        activeStickyNote = null;
        if (active.Card.IsKeyboardFocusWithin) Keyboard.ClearFocus();
        active.Save();
    }

    private static string NoteName(int number) => $"스티커 메모 {number}";

    private Border StickyNoteCard(Guid? tabId, HomeWidget note, string name)
    {
        var content = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        DockPanel.SetDock(header, Dock.Top);
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap };
        notice.SetResourceReference(ForegroundProperty, "ErrorBrush");
        var key = (Tab: tabId, Note: note.NoteId!.Value);
        var draft = unsavedStickyNotes.TryGetValue(key, out var previous);
        var (text, format) = draft ? previous : (note.NoteText!, note.NoteFormat);
        if (draft) notice.Text = "저장하지 못한 메모입니다. 본문을 클릭한 뒤 다른 곳을 눌러 다시 저장하세요.";
        var remove = CommandButton("삭제", $"{name} 삭제", () =>
        {
            FinishStickyNoteEdit();
            if (!ConfirmStickyNoteRemoval(name) || !CalendarDialogs.TrySave(notice, () => ChangeStickyNote(tabId, key.Note, null))) return;
            unsavedStickyNotes.Remove(key);
            RenderHome();
        });
        remove.Content = DayBoxIcons.Draw(DayBoxIcons.Close, 13);
        remove.Padding = new Thickness(0);
        remove.Width = remove.MinHeight = 25;
        remove.ToolTip = AutomationProperties.GetName(remove);
        DockPanel.SetDock(remove, Dock.Right);
        header.Children.Add(remove);
        header.Children.Add(DayBoxIcons.WidgetLabel(name, DayBoxIcons.Edit, HomeWidgetKind.Note));
        content.Children.Add(header);

        var input = new RichTextBox(StickyNoteDocument.Create(text, format))
        {
            AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, Padding = new Thickness(8, 3, 4, 3), AllowDrop = false
        };
        input.SetResourceReference(RichTextBox.CaretBrushProperty, "WidgetAmberBrush");
        AutomationProperties.SetName(input, $"{name} 내용");
        DataObject.AddPastingHandler(input, (_, args) =>
        {
            if (args.SourceDataObject.GetDataPresent(DataFormats.UnicodeText))
                args.FormatToApply = DataFormats.UnicodeText;
            else args.CancelCommand();
        });
        var placeholder = new TextBlock { Text = "메모를 작성하세요", FontSize = 13, Margin = new Thickness(8, 3, 0, 0),
            IsHitTestVisible = false };
        placeholder.SetResourceReference(ForegroundProperty, "MutedBrush");
        var body = new Border { BorderThickness = new Thickness(2, 0, 0, 0),
            Child = new Grid { Children = { input, placeholder } } };
        body.SetResourceReference(Border.BorderBrushProperty, "WidgetAmberBrush");
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0),
            Visibility = Visibility.Collapsed };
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
            button.MinWidth = button.Width = 29;
            button.MinHeight = 25;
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
        DockPanel.SetDock(toolbar, Dock.Bottom);
        DockPanel.SetDock(notice, Dock.Bottom);
        content.Children.Add(toolbar);
        content.Children.Add(notice);
        content.Children.Add(body);
        var card = new Border { Child = content, Padding = new Thickness(10) };
        card.SetResourceReference(StyleProperty, "PanelCard");

        input.GotKeyboardFocus += (_, _) =>
        {
            if (activeStickyNote?.Card == card) return;
            FinishStickyNoteEdit();
            activeStickyNote = (card, Save);
            toolbar.Visibility = Visibility.Visible;
            body.BorderThickness = new Thickness(2);
            body.CornerRadius = new CornerRadius(4);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (activeStickyNote?.Card == card) card.BringIntoView();
            });
        };
        card.IsKeyboardFocusWithinChanged += (_, args) =>
        {
            if (args.NewValue is false && activeStickyNote?.Card == card) FinishStickyNoteEdit();
        };
        input.TextChanged += (_, _) => UpdatePlaceholder();
        UpdatePlaceholder();
        return card;

        void UpdatePlaceholder() => placeholder.Visibility = string.IsNullOrWhiteSpace(
            new TextRange(input.Document.ContentStart, input.Document.ContentEnd).Text) ? Visibility.Visible : Visibility.Collapsed;

        void Save()
        {
            toolbar.Visibility = Visibility.Collapsed;
            body.BorderThickness = new Thickness(2, 0, 0, 0);
            body.CornerRadius = new CornerRadius(0);
            var next = StickyNoteDocument.Read(input.Document);
            notice.Text = "";
            if (CalendarDialogs.TrySave(notice, () => ChangeStickyNote(tabId, key.Note, next.Text, next.Format)))
                unsavedStickyNotes.Remove(key);
            else unsavedStickyNotes[key] = next;
            QueueWidgetReflow();
        }
    }

    private static bool ConfirmStickyNoteRemoval(string name) =>
        CalendarDialogs.Confirm("스티커 메모 삭제", $"‘{name}’를 삭제할까요?", "삭제");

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
        SaveTabWidgets(tab, updated);
    }
}
