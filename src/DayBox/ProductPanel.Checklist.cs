using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace DayBox;

internal partial class ProductPanel
{
    private Border ChecklistCard(UserTab? tab, HomeWidget widget)
    {
        const double rowPitch = 37;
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
            var rows = Math.Max(1, (int)Math.Floor(e.NewSize.Height / rowPitch));
            if (rows == capacity) return;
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
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                var remove = IconButton(DayBoxIcons.Close, $"{item.Text} 삭제");
                remove.Click += (_, _) =>
                {
                    if (Save(items.Where((_, i) => i != position).ToArray())) RenderItems();
                };
                remove.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                var text = new TextBlock { Text = item.Text, TextTrimming = TextTrimming.CharacterEllipsis };
                var check = new CheckBox { Content = text, IsChecked = item.Done, ToolTip = item.Text,
                    Padding = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(check, item.Text);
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
                var background = new Border { Child = row, Height = rowPitch, CornerRadius = new CornerRadius(6) };
                background.SetResourceReference(BackgroundProperty, "RaisedBrush");
                list.Children.Add(background);

                void UpdateText(bool done)
                {
                    text.TextDecorations = done ? TextDecorations.Strikethrough : null;
                    text.SetResourceReference(ForegroundProperty, done ? "MutedBrush" : "TextBrush");
                }
            }
        }
    }
}
