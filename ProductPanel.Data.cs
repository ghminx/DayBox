using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DayBox;

internal partial class ProductPanel
{
    private const string BackupFilter = "DayBox 백업 (*.daybox)|*.daybox";
    internal event Action? RestoredStateChanged;

    private void DataSettings_Click(object sender, RoutedEventArgs e) => OpenDataSettings();

    internal void OpenDataSettings()
    {
        if (editingLayout) return;
        store.CheckAutomaticBackup(DateTime.Now);

        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, error) = CalendarDialogs.CreateWindow("데이터", form, 460, null);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 10, 4, 0) };
        form.Children.Add(new TextBlock
        {
            Text = "일정·실행 덱과 화면 설정을 백업 파일 하나로 저장합니다.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
        });
        AddOption("백업 내보내기", "파일을 저장할 위치를 선택합니다.", Export);
        AddOption("다른 PC에서 가져오기", "일정과 실행 덱을 교체합니다. 이 PC의 화면 설정은 유지합니다.", () => Restore(full: false));
        AddOption("전체 복원", "일정·실행 덱·화면 설정을 백업 시점으로 되돌립니다.", () => Restore(full: true));
        var autoBackup = new TextBlock
        {
            Text = store.AutomaticBackupStatus, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 10, 4, 0)
        };
        autoBackup.SetResourceReference(ForegroundProperty, "MutedBrush");
        form.Children.Add(autoBackup);

        status.SetResourceReference(ForegroundProperty, "SuccessBrush");
        form.Children.Add(status);
        error.Margin = new Thickness(4, 4, 4, 0);
        form.Children.Add(error);
        var close = CalendarDialogs.DialogButton("닫기", window.Close);
        close.IsCancel = true;
        close.HorizontalAlignment = HorizontalAlignment.Right;
        form.Children.Add(close);
        window.ShowDialog();

        void AddOption(string name, string description, Action action)
        {
            var button = CalendarDialogs.DialogButton(name, action);
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            form.Children.Add(button);
            var hint = new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(9, 4, 0, 4) };
            hint.SetResourceReference(ForegroundProperty, "MutedBrush");
            form.Children.Add(hint);
        }

        void Export()
        {
            error.Text = status.Text = "";
            var picker = new SaveFileDialog
            {
                Title = "DayBox 백업 내보내기", FileName = $"DayBox-{DateTime.Now:yyyyMMdd-HHmmss}",
                Filter = BackupFilter, DefaultExt = ".daybox", AddExtension = true
            };
            if (picker.ShowDialog(window) != true) return;
            try
            {
                store.ExportBackup(picker.FileName);
                status.Text = $"백업을 저장했습니다. {Path.GetFileName(picker.FileName)}";
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex)) { error.Text = $"내보내지 못했습니다. {ex.Message}"; }
        }

        void Restore(bool full)
        {
            error.Text = status.Text = "";
            var picker = new OpenFileDialog { Title = "DayBox 백업 선택", Filter = BackupFilter };
            if (picker.ShowDialog(window) != true) return;

            string safety;
            try
            {
                using var backup = store.OpenBackup(picker.FileName);
                if (!ConfirmBackup(window, backup, Path.GetFileName(picker.FileName), full)) return;
                safety = store.RestoreBackup(backup, full);
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex))
            {
                error.Text = $"백업을 적용하지 못했습니다. {ex.Message}";
                return;
            }

            status.Text = (full ? "전체 복원이 완료되었습니다." : "일정과 실행 덱을 가져왔습니다.") +
                $"\n이전 데이터는 {Path.GetFileName(safety)}에 보관했습니다." +
                "\n이 PC에서 실행 경로가 달라진 항목은 덱 설정에서 수정하세요.";
            if (full)
            {
                state = store.ReadPanelState();
                options = store.ReadOptions();
                appearance = store.ReadAppearance();
                homeWidgets = store.ReadHomeWidgets();
                userTabs = store.ReadUserTabs(state);
                deckPreferences = store.ReadDeckPreferences();
                manageDeck = false;
                DeckColumns.SelectedItem = deckPreferences.Columns;
                SetBackgroundOpacity(appearance.BackgroundOpacity);
                RestorePlacement();
                ShowSavedTab();
                RestoredStateChanged?.Invoke();
            }
            else if (HomePage.Visibility == Visibility.Visible) RenderHome();
            else if (DeckPage.Visibility == Visibility.Visible) RenderDeck();
            else if (CalendarPage.Visibility == Visibility.Visible) RenderCalendar();
        }
    }

    private bool ConfirmBackup(Window owner, CalendarStore.BackupPreview backup, string name, bool full)
    {
        var current = store.DataCounts();
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, _) = CalendarDialogs.CreateWindow(full ? "전체 복원 확인" : "다른 PC에서 가져오기 확인", form, 465, owner);
        form.Children.Add(new TextBlock
        {
            Text = $"{name}\n백업 시각  {backup.CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}\n\n" +
                $"일정  {current.Schedules}건 → {backup.Counts.Schedules}건\n" +
                $"실행 버튼  {current.Buttons}개 → {backup.Counts.Buttons}개\n\n" +
                (full ? "현재 일정·실행 덱·화면 설정을 백업 내용으로 교체합니다." :
                        "현재 일정과 실행 덱을 백업 내용으로 교체합니다. 이 PC의 화면 설정은 유지합니다.") +
                "\n적용 전에 현재 데이터를 별도 파일로 백업합니다.",
            TextWrapping = TextWrapping.Wrap
        });
        var actions = CalendarDialogs.AddActions(form, window, full ? "전체 복원 적용" : "가져오기 적용", () => window.DialogResult = true);
        window.ContentRendered += (_, _) => ((Button)actions.Children[0]).Focus();
        return window.ShowDialog() == true;
    }
}
