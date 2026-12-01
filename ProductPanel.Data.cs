using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DayBox;

internal partial class ProductPanel
{
    private string? lastExportName;
    private (string File, bool Full)? restoreUndo;
    internal event Action? RestoredStateChanged;

    internal void OpenDataSettings()
    {
        if (editingLayout) return;
        store.CheckAutomaticBackup(DateTime.Now);

        var form = new StackPanel();
        var error = CalendarDialogs.ErrorText();
        var undo = new Button { Margin = new Thickness(0, 8, 0, 0) };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 10, 4, 0) };
        var emptyStatus = new Style(typeof(TextBlock)) { BasedOn = (Style)FindResource(typeof(TextBlock)) };
        emptyStatus.Triggers.Add(new Trigger { Property = TextBlock.TextProperty, Value = "",
            Setters = { new Setter(VisibilityProperty, Visibility.Collapsed) } });
        status.Style = emptyStatus;
        var columns = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        form.Children.Add(columns);
        var (localCard, local, localActions) = DataCard("이 PC의 데이터", DayBoxIcons.Database);
        var (restoreCard, restore, restoreActions) = DataCard("가져오기·복원", DayBoxIcons.Upload);
        Grid.SetRow(restoreCard, 1);
        columns.ColumnDefinitions[1].Width = columns.ColumnDefinitions[2].Width = new GridLength(0);
        columns.SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= 590;
            Grid.SetColumn(restoreCard, wide ? 2 : 0);
            Grid.SetRow(restoreCard, wide ? 0 : 1);
            columns.ColumnDefinitions[1].Width = new GridLength(wide ? 10 : 0);
            columns.ColumnDefinitions[2].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        };
        columns.Children.Add(localCard);
        columns.Children.Add(restoreCard);
        var schedules = DataFact(local, "일정");
        var buttons = DataFact(local, "Deck");
        var exported = DataFact(local, "최근 내보내기");
        RefreshCounts();
        exported.Text = lastExportName ?? "내보낸 파일 없음";
        localActions.Children.Add(PrimaryAction("백업 내보내기", DayBoxIcons.Download, Export));
        restore.Children.Add(DataCopy("백업 파일을 열면 반영할 데이터와 복원 범위를 확인할 수 있습니다."));
        restore.Children.Add(Detail(".daybox · DayBox 백업 파일"));
        restoreActions.Children.Add(PrimaryAction("백업 파일 열기", DayBoxIcons.Upload, PickBackup));
        var (scopeCard, scope, scopeActions) = DataCard("복원 범위", DayBoxIcons.Info);
        var (modes, _, _) = RestoreModes(interactive: false);
        scope.Children.Add(modes);
        var backupStatus = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), ToolTip = store.AutomaticBackupStatus };
        var backupLabel = DayBoxIcons.Label("Windows 앱의 자동 백업", DayBoxIcons.Database, bold: true);
        backupLabel.Margin = new Thickness(0, 0, 8, 0);
        backupStatus.Children.Add(backupLabel);
        backupStatus.Children.Add(Detail("하루 최대 1회 저장 · 최근 7개 보관"));
        scope.Children.Add(backupStatus);
        if (store.AutomaticBackupStatus.StartsWith("자동 백업 오류", StringComparison.Ordinal))
            scope.Children.Add(DataCopy(store.AutomaticBackupStatus));
        undo.Click += (_, _) => Undo();
        DayBoxIcons.SetButtonLabel(undo, "복원 전 상태로 되돌리기", DayBoxIcons.Refresh);
        undo.Visibility = restoreUndo.HasValue ? Visibility.Visible : Visibility.Collapsed;
        scopeActions.Children.Add(undo);
        form.Children.Add(scopeCard);

        status.SetResourceReference(ForegroundProperty, "SuccessBrush");
        form.Children.Add(status);
        error.Margin = new Thickness(4, 4, 4, 0);
        error.Style = emptyStatus;
        form.Children.Add(error);
        SettingsBody.Content = form;
        ShowPage(SettingsPage, SettingsSection.Data);

        void RefreshCounts()
        {
            var current = store.DataCounts();
            schedules.Text = $"{current.Schedules}건";
            buttons.Text = $"{current.Buttons}개";
        }

        void Export()
        {
            error.Text = status.Text = "";
            var file = DayBoxFilePicker.Pick("DayBox 백업 내보내기", DayBoxFilePicker.Mode.SaveFile,
                suggestedName: $"DayBox-{DateTime.Now:yyyyMMdd-HHmmss}", extensions: [".daybox"]);
            if (file is null) return;
            try
            {
                store.ExportBackup(file);
                lastExportName = Path.GetFileName(file);
                exported.Text = lastExportName;
                status.Text = $"백업을 저장했습니다. {lastExportName}";
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex)) { error.Text = $"내보내지 못했습니다. {ex.Message}"; }
        }

        void PickBackup()
        {
            error.Text = status.Text = "";
            var file = DayBoxFilePicker.Pick("DayBox 백업 선택", DayBoxFilePicker.Mode.OpenFile, extensions: [".daybox"]);
            if (file is null) return;

            try
            {
                using var backup = store.OpenBackup(file);
                if (ConfirmBackup(backup, Path.GetFileName(file)) is not { } full) return;
                var safety = store.RestoreBackup(backup, full);
                restoreUndo = (safety, full);
                undo.Visibility = Visibility.Visible;
                status.Text = (full ? "전체 복원이 완료되었습니다." : "일정과 Deck을 가져왔습니다. 화면 설정을 유지했습니다.") +
                    $"\n이전 데이터는 {Path.GetFileName(safety)}에 보관했습니다.";
                RefreshAfterRestore(full);
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex))
            {
                error.Text = $"백업을 적용하지 못했습니다. {ex.Message}";
            }
        }

        void Undo()
        {
            if (restoreUndo is not { } previous || !CalendarDialogs.Confirm("복원 전 상태로 되돌리기",
                previous.Full ? "일정, Deck, 화면 설정을 마지막 복원 직전의 상태로 교체합니다." :
                    "일정과 Deck을 마지막 가져오기 직전의 상태로 교체합니다.", "되돌리기", null)) return;
            error.Text = status.Text = "";
            try
            {
                using var backup = store.OpenBackup(previous.File);
                store.RestoreBackup(backup, previous.Full);
                restoreUndo = null;
                undo.Visibility = Visibility.Collapsed;
                status.Text = "가져오기·복원 이전 상태로 되돌렸습니다.";
                RefreshAfterRestore(previous.Full);
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex))
            {
                error.Text = $"이전 상태를 복원하지 못했습니다. {ex.Message}";
            }
        }

        void RefreshAfterRestore(bool full)
        {
            RefreshCounts();
            if (full)
            {
                (state, userTabs) = store.ReadPanelConfiguration();
                options = store.ReadOptions();
                appearance = store.ReadAppearance();
                homeWidgets = store.ReadHomeWidgets();
                brightness.ReloadShortcuts();
                manageDeck = false;
                RefreshTheme();
                SetBackgroundOpacity(appearance.BackgroundOpacity);
                RestorePlacement();
                RenderTabStrip();
                RestoredStateChanged?.Invoke();
            }
            else if (HomePage.Visibility == Visibility.Visible) RenderHome();
            else if (DeckPage.Visibility == Visibility.Visible) RenderDeck();
            else if (CalendarPage.Visibility == Visibility.Visible) RenderCalendar();
        }
    }

    private static TextBlock DataFact(Panel content, string label)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.42, GridUnitType.Star), MinWidth = 74 });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(Detail(label));
        var value = new TextBlock { FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 0, 0, 4) };
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        var border = new Border { Child = row, BorderThickness = new Thickness(0, 0, 0, 1), Margin = new Thickness(0, 0, 0, 4) };
        border.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
        content.Children.Add(border);
        return value;
    }

    private static TextBlock DataCopy(string text)
    {
        var copy = Detail(text);
        copy.TextWrapping = TextWrapping.Wrap;
        return copy;
    }

    private static Button PrimaryAction(string title, string icon, Action action)
    {
        var button = CalendarDialogs.DialogButton(title, action);
        button.SetResourceReference(StyleProperty, "PrimaryButton");
        DayBoxIcons.SetButtonLabel(button, title, icon);
        button.Margin = new Thickness(0, 10, 0, 0);
        return button;
    }

    private static (Border Card, StackPanel Content, WrapPanel Actions) DataCard(string title, string icon)
    {
        var body = new DockPanel();
        var actions = new WrapPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        var content = new StackPanel();
        var heading = DayBoxIcons.Label(title, icon, bold: true);
        heading.SetValue(TextBlock.FontSizeProperty, 17.0);
        heading.Margin = new Thickness(0, 0, 0, 8);
        content.Children.Add(heading);
        body.Children.Add(content);
        var card = new Border { Child = body };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return (card, content, actions);
    }

    private bool? ConfirmBackup(CalendarStore.BackupPreview backup, string name)
    {
        var current = store.DataCounts();
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, _) = CalendarDialogs.CreateWindow("가져오기·복원 확인", form, 530, null, Detail(name));
        var (modes, import, restore) = RestoreModes(interactive: true);
        modes.Margin = new Thickness(0, 0, 0, 12);
        form.Children.Add(modes);
        DataFact(form, "백업 시각").Text = backup.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        DataFact(form, "일정").Text = $"{current.Schedules} → {backup.Counts.Schedules}건";
        DataFact(form, "Deck").Text = $"{current.Buttons} → {backup.Counts.Buttons}개";
        var screen = DataFact(form, "화면 설정");
        form.Children.Add(DataCopy("선택한 범위의 데이터가 교체됩니다. 적용 전에 현재 데이터를 별도 파일로 보관합니다."));
        var actions = CalendarDialogs.AddActions(form, window, "가져오기", () => window.DialogResult = true);
        var apply = (Button)actions.Children[1];
        import.Checked += (_, _) => RefreshScope();
        restore.Checked += (_, _) => RefreshScope();
        import.IsChecked = true;
        window.ContentRendered += (_, _) => ((Button)actions.Children[0]).Focus();
        return window.ShowDialog() == true ? restore.IsChecked == true : null;

        void RefreshScope()
        {
            var full = restore.IsChecked == true;
            screen.Text = full ? "백업 시점으로 복원" : "현재 화면 배치 유지";
            DayBoxIcons.SetButtonLabel(apply, full ? "전체 복원" : "가져오기", DayBoxIcons.Check);
        }
    }

    private static (UniformGrid Layout, RadioButton Import, RadioButton Restore) RestoreModes(bool interactive)
    {
        var layout = new UniformGrid { Columns = 2 };
        var import = Mode("다른 PC에서 가져오기", "일정과 Deck을 교체하고 현재 화면 설정을 유지합니다.", DayBoxIcons.Upload);
        var restore = Mode("전체 복원", "일정·Deck·화면 설정을 백업 시점으로 되돌립니다.", DayBoxIcons.Refresh);
        layout.SizeChanged += (_, e) => layout.Columns = e.NewSize.Width < 400 ? 1 : 2;
        return (layout, import, restore);

        RadioButton Mode(string title, string description, string icon)
        {
            var content = new DockPanel();
            var glyph = DayBoxIcons.Draw(icon, 15, "FocusBrush");
            glyph.Margin = new Thickness(0, 1, 8, 0);
            glyph.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(glyph, Dock.Left);
            content.Children.Add(glyph);
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            labels.Children.Add(DataCopy(description));
            content.Children.Add(labels);
            var choice = new RadioButton { GroupName = "Restore", Margin = new Thickness(2), VerticalContentAlignment = VerticalAlignment.Stretch };
            choice.SetResourceReference(StyleProperty, "RestoreChoice");
            if (interactive)
            {
                choice.Content = content;
                System.Windows.Automation.AutomationProperties.SetName(choice, title);
                layout.Children.Add(choice);
            }
            else
            {
                var card = new Border { Child = content, Margin = new Thickness(2) };
                card.SetResourceReference(StyleProperty, "PanelCard");
                layout.Children.Add(card);
            }
            return choice;
        }
    }
}
