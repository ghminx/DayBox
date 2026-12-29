using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DayBox;

internal partial class ProductPanel
{
    private Border ChecklistCard(UserTab? tab, HomeWidget widget)
    {
        const int minRowHeight = 27, maxRowHeight = 33, gap = 3;
        double rowHeight = maxRowHeight;
        var items = widget.ChecklistItems ?? [];
        var page = 0;
        var capacity = 1;
        var body = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
        var pager = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var pageLabel = Detail("");
        pageLabel.Margin = new Thickness(5, 0, 5, 0);
        pageLabel.VerticalAlignment = VerticalAlignment.Center;
        var list = new StackPanel { ClipToBounds = true };
        var previous = IconButton(DayBoxIcons.Left, "이전 페이지");
        var next = IconButton(DayBoxIcons.Right, "다음 페이지");
        pager.Children.Add(previous);
        pager.Children.Add(pageLabel);
        pager.Children.Add(next);
        DockPanel.SetDock(pager, Dock.Right);
        header.Children.Add(pager);
        header.Children.Add(DayBoxIcons.WidgetLabel("체크리스트", DayBoxIcons.List, HomeWidgetKind.Checklist, 3));
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);

        var footer = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        const int inputHeight = 30;
        var input = CalendarDialogs.Input("", inputHeight);
        input.Height = inputHeight;
        input.Padding = new Thickness(9, 3, 9, 3);
        input.MaxLength = ChecklistItem.MaxLength;
        input.ToolTip = "할 일 입력";
        AutomationProperties.SetName(input, "할 일 입력");
        var add = IconButton(DayBoxIcons.Plus, "할 일 추가");
        add.SetResourceReference(StyleProperty, "PrimaryButton");
        add.Height = inputHeight;
        add.Margin = new Thickness(6, 0, 0, 0);
        add.IsEnabled = false;
        DockPanel.SetDock(add, Dock.Right);
        footer.Children.Add(add);
        footer.Children.Add(input);
        DockPanel.SetDock(footer, Dock.Bottom);
        body.Children.Add(footer);
        var error = Detail("");
        error.TextWrapping = TextWrapping.Wrap;
        error.SetResourceReference(ForegroundProperty, "ErrorBrush");
        error.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(error, Dock.Bottom);
        body.Children.Add(error);
        body.Children.Add(list);
        var card = new Border { Child = body, Padding = new Thickness(10) };
        card.SetResourceReference(StyleProperty, "PanelCard");
        AutomationProperties.SetName(card, "체크리스트");

        previous.Click += (_, _) => { page--; RenderItems(); };
        next.Click += (_, _) => { page++; RenderItems(); };
        add.Click += (_, _) => AddItem();
        input.TextChanged += (_, _) => add.IsEnabled = !string.IsNullOrWhiteSpace(input.Text);
        input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || !add.IsEnabled) return;
            e.Handled = true;
            AddItem();
        };
        list.SizeChanged += (_, e) =>
        {
            // 마지막 행 뒤에는 간격이 필요 없으므로 행 사이의 여백만 계산
            var height = e.NewSize.Height;
            var rows = Math.Max(1, (int)Math.Floor((height + gap) / (minRowHeight + gap)));
            rowHeight = Math.Clamp(Math.Floor((height + gap) / rows) - gap, minRowHeight, maxRowHeight);
            if (rows == capacity)
            {
                foreach (var child in list.Children.OfType<Border>()) child.Height = rowHeight;
                return;
            }
            page = page * capacity / rows;
            capacity = rows;
            RenderItems();
        };
        RenderItems();
        return card;

        static Button IconButton(string glyph, string label)
        {
            var button = new Button { Content = DayBoxIcons.Draw(glyph, 13), Padding = new Thickness(0),
                Width = 28, MinWidth = 28, MinHeight = 28, ToolTip = label };
            AutomationProperties.SetName(button, label);
            return button;
        }

        void AddItem()
        {
            var text = input.Text.Trim();
            if (text.Length == 0) return;
            if (items.Length >= ChecklistItem.Limit)
            {
                error.Text = $"체크리스트는 {ChecklistItem.Limit}개까지 추가할 수 있습니다.";
                error.Visibility = Visibility.Visible;
                return;
            }
            if (!Save([.. items, new ChecklistItem(text)])) return;
            page = (items.Length - 1) / capacity;
            input.Clear();
            RenderItems();
            input.Focus();
        }

        bool Save(ChecklistItem[] updated)
        {
            var currentTab = tab is null ? null : userTabs.First(item => item.Id == tab.Id);
            var widgets = (HomeWidget[])(currentTab?.Widgets ?? homeWidgets).Clone();
            var index = Array.FindIndex(widgets, item => item.Kind == HomeWidgetKind.Checklist);
            error.Text = "";
            var saved = CalendarDialogs.TrySave(error, () =>
            {
                if (index < 0) throw new InvalidOperationException("체크리스트를 찾을 수 없습니다.");
                widgets[index] = widgets[index] with { ChecklistItems = updated };
                SaveTabWidgets(currentTab, widgets);
            });
            error.Visibility = saved ? Visibility.Collapsed : Visibility.Visible;
            if (saved) items = updated;
            return saved;
        }

        void RenderItems()
        {
            var pageCount = Math.Max(1, (items.Length + capacity - 1) / capacity);
            page = Math.Min(page, pageCount - 1);
            pager.Visibility = pageCount > 1 ? Visibility.Visible : Visibility.Collapsed;
            pageLabel.Text = $"{page + 1} / {pageCount}";
            previous.IsEnabled = page > 0;
            next.IsEnabled = page < pageCount - 1;
            list.Children.Clear();
            if (items.Length == 0) list.Children.Add(Detail("아래에서 할 일을 추가하세요."));
            for (var index = page * capacity; index < Math.Min(items.Length, (page + 1) * capacity); index++)
            {
                var position = index;
                var item = items[position];
                var row = new DockPanel();
                var remove = new MenuItem { Header = "삭제" };
                remove.SetResourceReference(ForegroundProperty, "ErrorBrush");
                remove.Click += (_, _) =>
                {
                    if (Save(items.Where((_, i) => i != position).ToArray())) RenderItems();
                };
                var check = new CheckBox { IsChecked = item.Done, VerticalAlignment = VerticalAlignment.Center };
                var text = new TextBlock { Text = item.Text, TextTrimming = TextTrimming.CharacterEllipsis,
                    Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.IBeam };
                var host = new ContentControl { Content = text, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Center, Focusable = false, Margin = new Thickness(0, 0, 5, 0) };
                host.MouseDoubleClick += (_, e) =>
                {
                    if (e.ChangedButton != MouseButton.Left || host.Content != text) return;
                    e.Handled = true;
                    BeginEdit();
                };
                UpdateLabel();
                UpdateText(item.Done);
                check.Click += (_, _) =>
                {
                    var updated = (ChecklistItem[])items.Clone();
                    var done = check.IsChecked == true;
                    updated[position] = items[position] with { Done = done };
                    if (Save(updated)) UpdateText(done);
                    else check.IsChecked = items[position].Done;
                };
                row.Children.Add(check);
                row.Children.Add(host);
                var background = new Border { Child = row, Height = rowHeight,
                    Margin = new Thickness(0, list.Children.Count == 0 ? 0 : gap, 0, 0), CornerRadius = new CornerRadius(6) };
                background.SetResourceReference(BackgroundProperty, "RaisedBrush");
                background.ContextMenu = new ContextMenu { Items = { remove } };
                list.Children.Add(background);

                void UpdateLabel()
                {
                    text.Text = items[position].Text;
                    text.ToolTip = $"{text.Text} · 두 번 눌러 수정";
                    AutomationProperties.SetName(check, text.Text);
                }

                void BeginEdit()
                {
                    var editor = CalendarDialogs.Input(text.Text, minRowHeight);
                    editor.Padding = new Thickness(5, 2, 5, 2);
                    editor.MaxLength = ChecklistItem.MaxLength;
                    AutomationProperties.SetName(editor, "할 일 수정");
                    host.Content = editor;
                    editor.KeyDown += (_, e) =>
                    {
                        if (e.Key is not (Key.Enter or Key.Escape)) return;
                        e.Handled = true;
                        Finish(e.Key == Key.Enter);
                    };
                    editor.LostKeyboardFocus += (_, _) => Finish(true);
                    editor.Unloaded += (_, _) => PreviewMouseDown -= OutsideClick;
                    PreviewMouseDown += OutsideClick;
                    editor.Focus();
                    editor.SelectAll();

                    void OutsideClick(object sender, MouseButtonEventArgs e)
                    {
                        if (!editor.IsMouseOver) Finish(true);
                    }

                    void Finish(bool commit)
                    {
                        if (host.Content != editor) return;
                        var value = editor.Text.Trim();
                        if (commit && value.Length > 0 && value != items[position].Text)
                        {
                            var updated = (ChecklistItem[])items.Clone();
                            updated[position] = items[position] with { Text = value };
                            if (!Save(updated)) return;
                            UpdateLabel();
                        }
                        PreviewMouseDown -= OutsideClick;
                        host.Content = text;
                    }
                }

                void UpdateText(bool done)
                {
                    text.TextDecorations = done ? TextDecorations.Strikethrough : null;
                    text.SetResourceReference(ForegroundProperty, done ? "MutedBrush" : "TextBrush");
                }
            }
        }
    }
}
