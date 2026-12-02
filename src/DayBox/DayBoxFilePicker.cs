using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace DayBox;

internal static class DayBoxFilePicker
{
    internal enum Mode { OpenFile, OpenFolder, SaveFile }
    private sealed record Entry(string Path, string Label, bool Folder);

    internal static string? Pick(string title, Mode mode, Window? owner = null, string? initial = null,
        string? suggestedName = null, params string[] extensions)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow(title, form, 590, owner);
        var path = CalendarDialogs.Input("");
        var name = CalendarDialogs.Input(suggestedName ?? "");
        var list = new ListBox { Height = 230, DisplayMemberPath = nameof(Entry.Label) };
        list.SetResourceReference(FrameworkElement.StyleProperty, "FileList");
        list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "FileListRow");
        AutomationProperties.SetName(list, "파일과 폴더 목록");

        var folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? result = null;
        var up = new Button { Content = "상위" };
        up.Click += (_, _) => { if (Directory.GetParent(folder) is { } parent) Browse(parent.FullName); };
        var shortcuts = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        form.Children.Add(shortcuts);
        Shortcut("내 폴더", folder);
        Shortcut("바탕화면", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        Shortcut("문서", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        foreach (var disk in DriveInfo.GetDrives()) Shortcut(disk.Name, disk.Name);

        var location = new DockPanel();
        DockPanel.SetDock(up, Dock.Right);
        location.Children.Add(up);
        location.Children.Add(path);
        CalendarDialogs.AddField(form, "폴더 경로", location);
        form.Children.Add(list);
        CalendarDialogs.AddField(form, mode == Mode.OpenFolder ? "선택할 폴더" : "파일 이름 또는 전체 경로", name);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, mode == Mode.SaveFile ? "저장" : "선택", Apply);
        path.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Browse(path.Text);
        };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is Entry entry && (mode == Mode.OpenFolder || !entry.Folder)) name.Text = Path.GetFileName(entry.Path);
        };
        list.MouseDoubleClick += (_, e) => { if (e.OriginalSource is DependencyObject hit && ItemsControl.ContainerFromElement(list, hit) is ListBoxItem) OpenSelected(); };
        list.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; OpenSelected(); } };
        var start = Directory.Exists(initial) ? initial : File.Exists(initial) ? Path.GetDirectoryName(initial) : folder;
        Browse(start ?? folder);
        return window.ShowDialog() == true ? result : null;

        bool Matches(string file) => extensions.Length == 0 || extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

        void Shortcut(string label, string target)
        {
            if (target.Length == 0) return;
            var button = CalendarDialogs.DialogButton(label, () => Browse(target));
            button.Margin = new Thickness(0, 0, 5, 4);
            shortcuts.Children.Add(button);
        }

        void Browse(string target)
        {
            try
            {
                var next = Path.GetFullPath(target.Trim(), folder);
                var directories = Directory.EnumerateDirectories(next).OrderBy(item => item, StringComparer.CurrentCultureIgnoreCase)
                    .Select(item => new Entry(item, "▸  " + Path.GetFileName(item), true));
                var files = mode == Mode.OpenFolder ? Enumerable.Empty<Entry>() : Directory.EnumerateFiles(next).Where(Matches)
                    .OrderBy(item => item, StringComparer.CurrentCultureIgnoreCase).Select(item => new Entry(item, Path.GetFileName(item), false));
                list.ItemsSource = directories.Concat(files).ToArray();
                folder = next;
                path.Text = next;
                up.IsEnabled = Directory.GetParent(folder) is not null;
                if (mode != Mode.SaveFile) name.Clear();
                error.Text = "";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            { error.Text = "폴더를 열 수 없습니다. 경로와 접근 권한을 확인하세요."; }
        }

        void OpenSelected()
        {
            if (list.SelectedItem is not Entry entry) return;
            if (entry.Folder) Browse(entry.Path);
            else Apply();
        }

        void Apply()
        {
            try
            {
                var entered = name.Text.Trim();
                if (entered.Length == 0 && mode != Mode.OpenFolder) { error.Text = "파일 이름을 입력하거나 목록에서 선택하세요."; return; }
                var selected = entered.Length == 0 && mode == Mode.OpenFolder ? folder : Path.GetFullPath(entered, folder);
                if (mode != Mode.OpenFolder && Directory.Exists(selected)) { Browse(selected); return; }
                if (mode == Mode.SaveFile && !Path.HasExtension(selected) && extensions.Length == 1) selected += extensions[0];
                var valid = mode switch
                {
                    Mode.OpenFolder => Directory.Exists(selected),
                    Mode.OpenFile => File.Exists(selected) && Matches(selected),
                    _ => Directory.Exists(Path.GetDirectoryName(selected)) && Matches(selected)
                };
                if (!valid) { error.Text = "경로와 지원되는 파일 형식을 확인하세요."; return; }
                if (mode == Mode.SaveFile && File.Exists(selected) &&
                    !CalendarDialogs.Confirm("기존 파일 교체", $"{Path.GetFileName(selected)} 파일을 교체할까요?", "교체", window)) return;
                result = selected;
                window.DialogResult = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            { error.Text = "경로를 확인하세요."; }
        }
    }
}
