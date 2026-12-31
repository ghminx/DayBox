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
        var card = new Border { Padding = new Thickness(10) };
        card.SetResourceReference(StyleProperty, "PanelCard");
        card.IsKeyboardFocusWithinChanged += (_, args) =>
        {
            if (args.NewValue is false && activeStickyNote?.Card == card) FinishStickyNoteEdit();
        };
        RenderStickyNote(card, tabId, note, name);
        return card;
    }

    private void RenderStickyNote(Border card, Guid? tabId, HomeWidget note, string name)
    {
        var content = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        var overlay = new Canvas { IsHitTestVisible = false };
        var heading = new Grid { Children = { header, overlay } };
        DockPanel.SetDock(heading, Dock.Top);
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap };
        notice.SetResourceReference(ForegroundProperty, "ErrorBrush");
        var key = (Tab: tabId, Note: note.NoteId!.Value);
        var pages = note.Pages();
        var selected = note.Tabs?.Selected ?? 0;
        var current = pages[selected];
        var draft = unsavedStickyNotes.TryGetValue(key, out var previous);
        var (text, format) = draft ? previous : (current.Text, current.Format);
        if (draft) notice.Text = "저장하지 못한 메모입니다. 본문을 클릭한 뒤 다른 곳을 눌러 다시 저장하세요.";
        bool Ready()
        {
            FinishStickyNoteEdit();
            return !unsavedStickyNotes.ContainsKey(key);
        }

        bool Apply(NotePage[] next, int index, TextBlock? error = null)
        {
            if (!CalendarDialogs.TrySave(error ?? notice, () => ChangeStickyNote(tabId, key.Note, next, index))) return false;
            RenderStickyNote(card, tabId, note.WithPages(next, index), name);
            return true;
        }

        Button HeaderButton(string label, string glyph, Action click)
        {
            var button = CommandButton(label, label, click);
            button.Content = DayBoxIcons.Draw(glyph, 13);
            button.Padding = new Thickness(0);
            button.Width = button.MinHeight = 25;
            DockPanel.SetDock(button, Dock.Right);
            header.Children.Add(button);
            return button;
        }
        HeaderButton("현재 메모 삭제", DayBoxIcons.Close, () =>
        {
            if (!Ready() || !ConfirmStickyNoteRemoval(current.Name)) return;
            Apply(pages.Where((_, i) => i != selected).ToArray(), Math.Max(0, Math.Min(selected, pages.Length - 2)));
        }).IsEnabled = pages.Length > 1;
        HeaderButton("메모 추가", DayBoxIcons.Plus, () =>
        {
            if (!Ready()) return;
            var number = pages.Length + 1;
            while (pages.Any(page => page.Name == $"메모 {number}")) number++;
            Apply([.. pages, new($"메모 {number}", "")], pages.Length);
        });
        var label = DayBoxIcons.WidgetLabel("스티커 메모", DayBoxIcons.Edit, HomeWidgetKind.Note, 2);
        label.Margin = new Thickness(0, 0, 6, 0);
        header.Children.Add(label);
        header.SizeChanged += (_, e) =>
        {
            label.Visibility = e.NewSize.Width < 200 ? Visibility.Collapsed : Visibility.Visible;
            label.Children.OfType<TextBlock>().Single().Visibility =
                e.NewSize.Width < 285 ? Visibility.Collapsed : Visibility.Visible;
        };
        content.Children.Add(heading);

        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        var scroll = new ScrollViewer { Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalContentAlignment = VerticalAlignment.Center };
        var tabs = new DockPanel();
        header.Children.Add(tabs);
        var menu = new ContextMenu();
        var more = CommandButton("메모 목록", "메모 목록", () => menu.IsOpen = true);
        more.Content = DayBoxIcons.Draw("M3 6L8 11L13 6", 11);
        more.Width = more.MinHeight = 25;
        more.Padding = new Thickness(0);
        more.Visibility = Visibility.Collapsed;
        menu.PlacementTarget = more;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        DockPanel.SetDock(more, Dock.Right);
        tabs.Children.Add(more);
        tabs.Children.Add(scroll);
        void FitTabs()
        {
            more.Visibility = strip.DesiredSize.Width > tabs.ActualWidth ? Visibility.Visible : Visibility.Collapsed;
            RevealSelected();
        }
        void RevealSelected()
        {
            var active = (Button)strip.Children[selected];
            var left = active.TranslatePoint(new Point(), strip).X;
            scroll.ScrollToHorizontalOffset(Math.Max(0, left - Math.Max(0, scroll.ViewportWidth - active.ActualWidth)));
        }
        tabs.SizeChanged += (_, _) => FitTabs();
        strip.SizeChanged += (_, _) => FitTabs();
        scroll.PreviewMouseWheel += (_, e) =>
        {
            if (scroll.ScrollableWidth <= 0) return;
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - Math.Sign(e.Delta) * 72);
            e.Handled = true;
        };
        for (int i = 0; i < pages.Length; i++)
        {
            int index = i;
            var title = pages[i].Name;
            void SelectPage()
            {
                if (index != selected && Ready()) Apply(pages, index);
            }
            var item = new MenuItem { Header = new TextBlock { Text = title }, IsChecked = index == selected };
            item.Click += (_, _) => SelectPage();
            menu.Items.Add(item);
            var button = CommandButton(title, title, SelectPage);
            button.Content = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis };
            button.ToolTip = $"{title} · 드래그로 순서 변경 · 두 번 눌러 이름 변경";
            button.MaxWidth = 116;
            button.MinHeight = 23;
            button.Padding = new Thickness(6, 2, 6, 2);
            button.BorderThickness = new Thickness(0);
            if (i == selected)
            {
                button.SetResourceReference(BackgroundProperty, "SelectionBrush");
                button.SetResourceReference(ForegroundProperty, "TextBrush");
                scroll.SizeChanged += (_, _) => RevealSelected();
            }
            else button.Background = Brushes.Transparent;
            button.PreviewMouseDoubleClick += (_, args) =>
            {
                if (args.ChangedButton != MouseButton.Left || !Ready()) return;
                args.Handled = true;
                var form = new StackPanel { Margin = new Thickness(18) };
                var (window, error) = CalendarDialogs.CreateWindow("메모 이름 변경", form, 340, Window.GetWindow(this));
                var field = CalendarDialogs.Input(title);
                field.MaxLength = NoteTabs.MaxNameLength;
                CalendarDialogs.AddField(form, "메모 이름", field);
                form.Children.Add(error);
                CalendarDialogs.AddActions(form, window, "저장", () =>
                {
                    var value = field.Text.Trim();
                    if (!NoteTabs.ValidName(value))
                    {
                        error.Text = $"제어 문자 없이 1~{NoteTabs.MaxNameLength}자로 입력하세요.";
                        return;
                    }
                    var renamed = (NotePage[])pages.Clone();
                    renamed[index] = pages[index] with { Name = value };
                    if (Apply(renamed, index, error)) window.DialogResult = true;
                });
                window.Loaded += (_, _) => { field.Focus(); field.SelectAll(); };
                window.ShowDialog();
            };
            strip.Children.Add(button);
        }

        if (pages.Length > 1)
        {
            AttachNoteDrag(strip, scroll, overlay, (from, to) =>
            {
                if (!Ready()) return;
                var next = MoveNotePage(pages, selected, from, to);
                Apply(next.Pages, next.Selected);
            });
        }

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
        card.Child = content;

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
        input.TextChanged += (_, _) => UpdatePlaceholder();
        UpdatePlaceholder();

        void UpdatePlaceholder() => placeholder.Visibility = string.IsNullOrWhiteSpace(
            new TextRange(input.Document.ContentStart, input.Document.ContentEnd).Text) ? Visibility.Visible : Visibility.Collapsed;

        void Save()
        {
            toolbar.Visibility = Visibility.Collapsed;
            body.BorderThickness = new Thickness(2, 0, 0, 0);
            body.CornerRadius = new CornerRadius(0);
            var next = StickyNoteDocument.Read(input.Document);
            notice.Text = "";
            var old = pages[selected];
            if (old.Text.ReplaceLineEndings("\n") == next.Text &&
                (old.Format is null ? next.Format is null : next.Format is not null &&
                    old.Format.Marks.SequenceEqual(next.Format.Marks) && old.Format.Bullets.SequenceEqual(next.Format.Bullets)))
            {
                unsavedStickyNotes.Remove(key);
                return;
            }
            pages[selected] = old with { Text = next.Text, Format = next.Format };
            if (CalendarDialogs.TrySave(notice, () => ChangeStickyNote(tabId, key.Note, pages, selected)))
                unsavedStickyNotes.Remove(key);
            else { pages[selected] = old; unsavedStickyNotes[key] = next; }
            QueueWidgetReflow();
        }
    }

    private static (NotePage[] Pages, int Selected) MoveNotePage(NotePage[] pages, int selected, int from, int to)
    {
        var reordered = pages.ToList();
        reordered.RemoveAt(from);
        reordered.Insert(to, pages[from]);
        return (reordered.ToArray(), reordered.FindIndex(page => ReferenceEquals(page, pages[selected])));
    }

    private static bool ConfirmStickyNoteRemoval(string name) =>
        CalendarDialogs.Confirm("스티커 메모 삭제", $"‘{name}’를 삭제할까요?", "삭제");

    private void ChangeStickyNote(Guid? tabId, Guid noteId, NotePage[] pages, int selected)
    {
        UpdateWidget(tabId, HomeWidgetKind.Note, item => item.WithPages(pages, selected), noteId);
    }
}
