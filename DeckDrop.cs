using System;
using System.IO;

namespace DayBox;

internal static class DeckDrop
{
    internal static DeckEntry? FromUrl(string value)
    {
        if (!DeckTarget.TryWebUrl(value, out var uri)) return null;
        return Entry(DeckAction.Url, uri!.Host, uri.AbsoluteUri, "globe");
    }

    internal static DeckEntry? FromPath(string path)
    {
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] is not ('\\' or '/'))
            return null;
        try
        {
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var root = Path.GetPathRoot(path)!;
            if (new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.CDRom) ||
                path.AsSpan(root.Length).Contains(':')) return null;

            // 공유 경로로 이어지는 재분석 지점의 대상 조회 방지
            var current = root;
            var attributes = FileAttributes.Directory;
            foreach (var part in path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, part);
                attributes = File.GetAttributes(current);
                if (attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            }

            if (attributes.HasFlag(FileAttributes.Directory))
                return Entry(DeckAction.Folder, Path.GetFileName(path), path, "folder");
            return Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".url" => null,
                ".exe" or ".lnk" => Entry(DeckAction.App, Path.GetFileNameWithoutExtension(path), path, "app"),
                _ => Entry(DeckAction.File, Path.GetFileName(path), path, "file")
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private static DeckEntry? Entry(DeckAction kind, string name, string target, string icon)
    {
        if (DeckTarget.Validate(kind, target) is not null) return null;
        if (string.IsNullOrWhiteSpace(name)) name = target;
        return new(0, name[..Math.Min(64, name.Length)], kind, target, icon, "#BFA9FF", false);
    }
}
