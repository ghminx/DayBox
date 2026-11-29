using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DayBox;

internal static class StartupRecoveryDialog
{
    public static bool Show(string databasePath)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, error) = CalendarDialogs.CreateWindow("손상된 데이터베이스 복구", form, 500, null);
        CalendarStore.BackupPreview? backup = null;
        form.Children.Add(new TextBlock
        {
            Text = "DayBox 데이터베이스를 읽을 수 없습니다. 복원할 .daybox 파일을 선택하세요.\n" +
                "선택한 백업으로 복구하기 전에 기존 DB와 SQLite 로그를 Backups 폴더에 보존합니다.",
            TextWrapping = TextWrapping.Wrap
        });
        var selection = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 12, 4, 0) };
        form.Children.Add(selection);
        form.Children.Add(error);
        var actions = CalendarDialogs.AddActions(form, window, "복구 적용", Recover);
        var apply = (Button)actions.Children[1];
        apply.IsEnabled = false;
        apply.IsDefault = false;
        form.Children.Insert(1, CalendarDialogs.DialogButton("백업 선택", ChooseBackup));

        try { return window.ShowDialog() == true; }
        finally { backup?.Dispose(); }

        void ChooseBackup()
        {
            var folder = Path.Combine(Path.GetDirectoryName(databasePath)!, "Backups");
            var picker = new OpenFileDialog
            {
                Title = "DayBox 백업 선택", Filter = "DayBox 백업 (*.daybox)|*.daybox",
                InitialDirectory = Directory.Exists(folder) ? folder : Path.GetDirectoryName(databasePath)
            };
            if (picker.ShowDialog(window) != true) return;
            backup?.Dispose();
            backup = null;
            selection.Text = error.Text = "";
            apply.IsEnabled = false;
            try
            {
                backup = CalendarStore.ReadBackup(picker.FileName);
                selection.Text = $"{Path.GetFileName(picker.FileName)}\n" +
                    $"백업 시각  {backup.CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}\n" +
                    $"일정 {backup.Counts.Schedules}건 · 실행 버튼 {backup.Counts.Buttons}개 및 화면 설정";
                apply.IsEnabled = true;
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex)) { error.Text = $"백업을 읽을 수 없습니다. {ex.Message}"; }
        }

        void Recover()
        {
            if (backup is null) return;
            try
            {
                CalendarStore.RecoverDatabase(databasePath, backup);
                window.DialogResult = true;
            }
            catch (Exception ex) when (CalendarStore.IsBackupError(ex)) { error.Text = $"복구하지 못했습니다. {ex.Message}"; }
        }
    }
}
