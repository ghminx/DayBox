using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DayBox;

internal partial class ProductPanel
{
    private string RestorePanelBackup(CalendarStore.BackupPreview backup, bool full)
    {
        if (full)
        {
            FinishStickyNoteEdit();
            if (unsavedStickyNotes.Count > 0)
                throw new InvalidOperationException("저장하지 못한 스티커 메모가 있습니다. 메모를 저장한 뒤 다시 시도하세요.");
        }
        return store.RestoreBackup(backup, full);
    }

    private string? lastExportName;
    private (string File, bool Full)? restoreUndo;
    internal event Action? RestoredStateChanged;

    internal void OpenDataSettings()
    {
        if (editingLayout) return;
        store.CheckAutomaticBackup(DateTime.Now);
        var automaticStatus = DataCopy(store.AutomaticBackupStatus);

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
        var (localCard, local, localActions) = DataCard("전체 데이터", DayBoxIcons.Database);
        var (transferCard, transfer, transferActions) = DataCard("일정만", DayBoxIcons.Calendar);
        Grid.SetRow(transferCard, 1);
        columns.ColumnDefinitions[1].Width = columns.ColumnDefinitions[2].Width = new GridLength(0);
        columns.SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= 590;
            Grid.SetColumn(transferCard, wide ? 2 : 0);
            Grid.SetRow(transferCard, wide ? 0 : 1);
            columns.ColumnDefinitions[1].Width = new GridLength(wide ? 10 : 0);
            columns.ColumnDefinitions[2].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        };
        columns.Children.Add(localCard);
        columns.Children.Add(transferCard);
        local.Children.Add(DataCopy("일정, Deck, 홈 위젯과 화면 설정을 함께 보관합니다."));
        var exported = DataFact(local, "최근 전체 백업");
        exported.Text = lastExportName ?? "내보낸 파일 없음";
        var scheduleCopy = DataCopy("");
        localActions.Children.Add(DataAction("전체 내보내기", DayBoxIcons.Download, () => Export(full: true)));
        localActions.Children.Add(DataAction("전체 가져오기", DayBoxIcons.Upload, () => PickBackup(full: true)));
        transfer.Children.Add(scheduleCopy);
        RefreshCounts();
        transferActions.Children.Add(DataAction("일정 내보내기", DayBoxIcons.Download, () => Export(full: false), primary: true));
        transferActions.Children.Add(DataAction("일정 가져오기", DayBoxIcons.Upload, () => PickBackup(full: false)));
        var (scopeCard, scope, scopeActions) = DataCard("자동 전체 백업", DayBoxIcons.Info);
        scope.Children.Add(DataCopy("변경을 저장할 때마다 오늘 백업을 갱신하며 최근 7개를 보관합니다."));
        scope.Children.Add(automaticStatus);
        undo.Click += (_, _) => Undo();
        DayBoxIcons.SetButtonLabel(undo, "가져오기 전으로 되돌리기", DayBoxIcons.Refresh);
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
            scheduleCopy.Text = $"일정 {store.DataCounts().Schedules}건을 전송할 수 있습니다. 받는 PC의 Deck과 홈 설정은 유지됩니다.";
        }

        void Export(bool full)
        {
            error.Text = status.Text = "";
            try
            {
                if (full) Directory.CreateDirectory(store.LocalBackupDirectory);
                var extension = full ? CalendarStore.BackupExtension : CalendarStore.ScheduleTransferExtension;
                var dialog = new SaveFileDialog
                {
                    Title = full ? "전체 내보내기" : "일정 내보내기",
                    InitialDirectory = full ? store.LocalBackupDirectory : "",
                    FileName = $"DayBox-{(full ? "백업" : "일정")}-{DateTime.Now:yyyyMMdd-HHmmss}",
                    Filter = $"DayBox 파일 (*{extension})|*{extension}",
                    DefaultExt = extension, AddExtension = true, OverwritePrompt = true
                };
                if (dialog.ShowDialog() != true) return;
                var file = dialog.FileName;
                if (!Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"파일 이름에 {extension} 확장자를 사용하세요.");
                var name = Path.GetFileName(file);
                if (full)
                {
                    store.ExportBackup(file);
                    lastExportName = exported.Text = name;
                }
                else store.ExportSchedules(file);
                status.Text = full ? $"전체 데이터를 내보냈습니다. {name}" : $"일정을 내보냈습니다. {name}";
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex)) { error.Text = $"내보내지 못했습니다. {ex.Message}"; }
        }

        void PickBackup(bool full)
        {
            error.Text = status.Text = "";
            try
            {
                var extension = CalendarStore.ScheduleTransferExtension;
                var backupExtension = CalendarStore.BackupExtension;
                var dialog = new OpenFileDialog
                {
                    Title = full ? "전체 가져오기" : "일정 가져오기",
                    InitialDirectory = full && Directory.Exists(store.LocalBackupDirectory) ? store.LocalBackupDirectory : "",
                    Filter = full ? $"DayBox 전체 백업 (*{backupExtension})|*{backupExtension}" :
                        $"DayBox 일정 및 백업 (*{extension};*{backupExtension})|*{extension};*{backupExtension}",
                    CheckFileExists = true
                };
                if (dialog.ShowDialog() != true) return;
                var file = dialog.FileName;
                using var backup = store.OpenBackup(file);
                if (!ConfirmBackup(backup, Path.GetFileName(file), full)) return;
                var safety = RestorePanelBackup(backup, full);
                restoreUndo = (safety, full);
                undo.Visibility = Visibility.Visible;
                status.Text = (full ? "전체 데이터를 가져왔습니다." : "일정을 가져왔습니다. 달력과 Home의 오늘 일정에 반영됩니다.") +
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
            if (restoreUndo is not { } previous || !CalendarDialogs.Confirm("가져오기 전으로 되돌리기",
                previous.Full ? "일정, Deck, 화면 설정을 마지막 가져오기 직전의 상태로 교체합니다." :
                    "일정을 마지막 가져오기 직전으로 되돌립니다. Deck과 홈 설정은 유지합니다.", "되돌리기", null)) return;
            error.Text = status.Text = "";
            try
            {
                using var backup = store.OpenBackup(previous.File);
                RestorePanelBackup(backup, previous.Full);
                restoreUndo = null;
                undo.Visibility = Visibility.Collapsed;
                status.Text = "가져오기 이전 상태로 되돌렸습니다.";
                RefreshAfterRestore(previous.Full);
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex))
            {
                error.Text = $"이전 상태를 복원하지 못했습니다. {ex.Message}";
            }
        }

        void RefreshAfterRestore(bool full)
        {
            store.CheckAutomaticBackup(DateTime.Now);
            automaticStatus.Text = store.AutomaticBackupStatus;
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

    private static Button DataAction(string title, string icon, Action action, bool primary = false)
    {
        var button = CalendarDialogs.DialogButton(title, action);
        if (primary) button.SetResourceReference(StyleProperty, "PrimaryButton");
        DayBoxIcons.SetButtonLabel(button, title, icon);
        button.Margin = new Thickness(0, 10, 6, 0);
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

    private bool ConfirmBackup(CalendarStore.BackupPreview backup, string name, bool full)
    {
        var current = store.DataCounts();
        var form = new StackPanel { Margin = new Thickness(20) };
        var title = full ? "전체 가져오기" : "일정 가져오기";
        var (window, _) = CalendarDialogs.CreateWindow(title, form, 530, null, Detail(name));
        DataFact(form, "백업 시각").Text = backup.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        DataFact(form, "일정").Text = $"{current.Schedules} → {backup.Counts.Schedules}건";
        DataFact(form, "Deck").Text = full ? $"{current.Buttons} → {backup.Counts.Buttons}개" : "현재 Deck 유지";
        DataFact(form, "홈·화면 설정").Text = full ? "백업 시점으로 복원" : "현재 설정 유지";
        var description = full ? "일정·Deck·화면 설정을 백업 시점으로 되돌립니다." : "현재 일정 전체를 파일의 일정으로 교체합니다.";
        form.Children.Add(DataCopy($"{description} 적용 전에 현재 데이터를 별도 파일로 보관합니다."));
        var actions = CalendarDialogs.AddActions(form, window, title, () => window.DialogResult = true);
        window.ContentRendered += (_, _) => ((Button)actions.Children[0]).Focus();
        return window.ShowDialog() == true;
    }
}
