using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private Border SnippetsCard(Guid? tabId, HomeWidget widget)
    {
        var snippets = widget.Snippets ?? [];
        var title = new TextBlock { Text = "자주 쓰는 문구", FontWeight = FontWeights.Bold, FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var add = new Button { Content = "문구 추가", MinWidth = 0, Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(6, 0, 0, 0) };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(add, Dock.Right);
        header.Children.Add(add);
        header.Children.Add(title);

        var tiles = new UniformGrid();
        var empty = Detail("등록된 문구가 없습니다.");
        var list = new SnippetScroll(tiles);
        var body = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        DockPanel.SetDock(empty, Dock.Top);
        body.Children.Add(empty);
        body.Children.Add(list);
        var card = new Border { Child = body, Padding = new Thickness(10) };
        card.SetResourceReference(StyleProperty, "PanelCard");
        AutomationProperties.SetName(card, "자주 쓰는 문구");
        AutomationProperties.SetLiveSetting(title, AutomationLiveSetting.Polite);
        var feedbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        add.Click += (_, _) => EditSnippet(null);
        feedbackTimer.Tick += (_, _) => ResetFeedback();
        card.Unloaded += (_, _) => ResetFeedback();
        RenderSnippets();
        return card;

        void ResetFeedback()
        {
            feedbackTimer.Stop();
            title.Text = "자주 쓰는 문구";
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        }

        void RenderSnippets()
        {
            tiles.Children.Clear();
            empty.Visibility = snippets.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            list.Visibility = snippets.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            add.IsEnabled = snippets.Length < SavedSnippet.Limit;
            for (var index = 0; index < snippets.Length; index++)
            {
                var position = index;
                var snippet = snippets[position];
                var copy = new Button
                {
                    Content = new TextBlock { Text = snippet.Name, TextTrimming = TextTrimming.CharacterEllipsis },
                    MinWidth = 0, MinHeight = 32, Margin = new Thickness(0, 0, 6, 6),
                    Padding = new Thickness(8, 3, 8, 3), HorizontalContentAlignment = HorizontalAlignment.Left,
                    ToolTip = $"{snippet.Name} 복사"
                };
                AutomationProperties.SetName(copy, $"{snippet.Name} 복사");
                AutomationProperties.SetHelpText(copy, "오른쪽 클릭 또는 Shift+F10으로 수정·삭제 메뉴 열기");
                var menu = new ContextMenu();
                var edit = new MenuItem { Header = "수정" };
                var delete = new MenuItem { Header = "삭제" };
                edit.Click += (_, _) => EditSnippet(position);
                delete.Click += (_, _) => DeleteSnippet(position);
                menu.Items.Add(edit);
                menu.Items.Add(delete);
                copy.ContextMenu = menu;
                copy.Click += (_, _) =>
                {
                    try
                    {
                        Clipboard.SetText(snippet.Text);
                        title.Text = "복사됨";
                        title.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
                    }
                    catch (ExternalException)
                    {
                        title.Text = "복사하지 못했습니다.";
                        title.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
                    }
                    (System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(title)
                        ?? System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(title))
                        ?.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
                    feedbackTimer.Stop();
                    feedbackTimer.Start();
                };
                tiles.Children.Add(copy);
            }
        }

        void EditSnippet(int? position)
        {
            var item = position is int index ? snippets[index] : null;
            var form = new StackPanel { Margin = new Thickness(18) };
            var name = CalendarDialogs.Input(item?.Name ?? "");
            name.MaxLength = SavedSnippet.NameLimit;
            name.Margin = new Thickness(0, 2, 0, 10);
            var text = CalendarDialogs.Input(item?.Text ?? "", multiline: true);
            text.Height = 176;
            text.Margin = new Thickness(0, 2, 0, 0);
            text.VerticalContentAlignment = VerticalAlignment.Stretch;
            text.MaxLength = SavedSnippet.TextLimit;
            CalendarDialogs.AddField(form, "이름", name);
            CalendarDialogs.AddField(form, "문구", text);
            var (window, error) = CalendarDialogs.CreateWindow(item is null ? "문구 추가" : "문구 편집", form, 420, Window.GetWindow(card));
            error.Visibility = Visibility.Collapsed;
            form.Children.Add(error);
            CalendarDialogs.AddActions(form, window, "저장", () =>
            {
                var next = new SavedSnippet(name.Text.Trim(), text.Text);
                if (!next.IsValid())
                {
                    error.Text = "이름과 문구를 입력하세요.";
                    error.Visibility = Visibility.Visible;
                    return;
                }
                var updated = snippets.ToList();
                if (position is int editIndex) updated[editIndex] = next;
                else updated.Add(next);
                if (Save(updated.ToArray(), error)) window.DialogResult = true;
                else error.Visibility = Visibility.Visible;
            });
            FocusManager.SetFocusedElement(window, name);
            if (window.ShowDialog() != true) return;
            RenderSnippets();
            QueueWidgetReflow();
        }

        void DeleteSnippet(int position)
        {
            var owner = Window.GetWindow(card);
            if (!CalendarDialogs.Confirm("문구 삭제", $"‘{snippets[position].Name}’ 문구를 삭제할까요?", "삭제", owner)) return;
            var error = CalendarDialogs.ErrorText();
            if (!Save(snippets.Where((_, i) => i != position).ToArray(), error))
            {
                CalendarDialogs.Alert("문구 삭제", error.Text, owner);
                return;
            }
            RenderSnippets();
            QueueWidgetReflow();
        }

        bool Save(SavedSnippet[] updated, TextBlock error)
        {
            if (!CalendarDialogs.TrySave(error, () =>
            {
                var current = tabId is { } id ? userTabs.First(tab => tab.Id == id) : null;
                var widgets = (current?.Widgets ?? homeWidgets).Select(item => item.Kind == HomeWidgetKind.Snippets
                    ? item with { Snippets = updated } : item).ToArray();
                SaveTabWidgets(current, widgets);
            })) return false;
            snippets = updated;
            return true;
        }
    }

    private sealed class SnippetScroll : ScrollViewer
    {
        private readonly UniformGrid tiles;

        internal SnippetScroll(UniformGrid tiles)
        {
            this.tiles = tiles;
            Content = tiles;
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        }

        protected override Size MeasureOverride(Size size)
        {
            var tall = double.IsFinite(size.Height) && size.Height >= 155 &&
                tiles.Children.Count <= size.Height / 38 * (size.Width >= 600 ? 2 : 1);
            var columns = size.Width >= 600 ? (tall ? 2 : 3) : size.Width >= 400 && !tall ? 2 : 1;
            tiles.Columns = Math.Min(Math.Max(1, tiles.Children.Count), columns);
            tiles.MinHeight = double.IsFinite(size.Height) ? size.Height : 0;
            return base.MeasureOverride(size);
        }
    }
}
