using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DayBox;

internal static class PortableUpdatePackage
{
    internal const string ManifestName = "DayBox.Portable.json";
    internal const string Executable = "DayBox.exe";
    private const int MaxEntries = 3000;
    private const long MaxExpandedBytes = 800L * 1024 * 1024;
    private static readonly string[] RequiredFiles =
    [
        Executable, "DayBox.dll", "DayBox.deps.json", "DayBox.runtimeconfig.json",
        "hostfxr.dll", "hostpolicy.dll", "coreclr.dll", "wpfgfx_cor3.dll", "e_sqlite3.dll",
        "Assets/Fonts/NanumSquareR.ttf", "LICENSE.txt", "ThirdPartyNotices.txt"
    ];

    internal static Version ReadVersion(string executable)
    {
        using var stream = File.OpenRead(executable);
        using var pe = new PEReader(stream);
        if (pe.PEHeaders.CoffHeader.Machine != Machine.Amd64)
            throw new InvalidDataException("DayBox Windows x64 실행 파일이 아닙니다.");
        var version = FileVersionInfo.GetVersionInfo(executable);
        if (version.OriginalFilename is not (Executable or "DayBox.dll") ||
            version.FileMajorPart < 0 || version.FileMinorPart < 0 || version.FileBuildPart < 0)
            throw new InvalidDataException("DayBox 실행 파일 버전을 확인할 수 없습니다.");
        return version.FilePrivatePart == 0
            ? new(version.FileMajorPart, version.FileMinorPart, version.FileBuildPart)
            : new(version.FileMajorPart, version.FileMinorPart, version.FileBuildPart, version.FilePrivatePart);
    }

    internal static void WriteManifest(string root)
    {
        EnsurePlainDirectory(root);
        var inventory = Inventory(root);
        var files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in inventory.Files) files.Add(name, Hash(Inside(root, name)));
        RequirePackageFiles(files.Keys);
        var version = ReadVersion(Path.Combine(root, Executable));
        RequireManagedVersion(root, version);
        using var manifest = new FileStream(Path.Combine(root, ManifestName), FileMode.CreateNew);
        JsonSerializer.Serialize(manifest, new Manifest(1, version.ToString(), files));
    }

    internal static void Validate(string root, Version version)
    {
        EnsurePlainDirectory(root);
        var inventory = Inventory(root);
        var filePath = Path.Combine(root, ManifestName);
        if (!File.Exists(filePath) || new FileInfo(filePath).Length > 512 * 1024)
            throw new ManualUpdateException("전용 배포 폴더를 확인할 수 없습니다.");

        using var file = File.OpenRead(filePath);
        var manifest = JsonSerializer.Deserialize<Manifest>(file);
        if (manifest is not { Format: 1, Files: { Count: > 0 and <= MaxEntries } } ||
            manifest.Version != version.ToString() ||
            !inventory.Files.SetEquals(manifest.Files.Keys))
            throw new ManualUpdateException("배포 목록이 현재 폴더와 일치하지 않습니다.");

        RequirePackageFiles(inventory.Files);
        var expectedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, hash) in manifest.Files)
        {
            var path = Inside(root, name);
            foreach (var directory in ParentNames(name)) expectedDirectories.Add(directory);
            if (!string.Equals(hash, Hash(path), StringComparison.OrdinalIgnoreCase))
                throw new ManualUpdateException($"배포 파일이 변경되었습니다. {name}");
        }
        if (!inventory.Directories.SetEquals(expectedDirectories) || ReadVersion(Path.Combine(root, Executable)) != version)
            throw new ManualUpdateException("배포 폴더 구성 또는 앱 버전이 일치하지 않습니다.");
        RequireManagedVersion(root, version);
    }

    internal static void Extract(string archivePath, string destination)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count is 0 or > MaxEntries) throw new InvalidDataException("ZIP 항목 수가 올바르지 않습니다.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new byte[81920];
        long remaining = MaxExpandedBytes;
        Directory.CreateDirectory(destination);
        foreach (var entry in archive.Entries)
        {
            var directory = entry.FullName.EndsWith('/');
            var name = directory ? entry.FullName[..^1] : entry.FullName;
            var path = Inside(destination, name);
            if (!seen.Add(name) || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                ((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000)
                throw new InvalidDataException("ZIP에 중복 경로 또는 링크가 있습니다.");

            if (directory)
            {
                if (entry.Length != 0) throw new InvalidDataException("ZIP 폴더에 파일 내용이 있습니다.");
                Directory.CreateDirectory(path);
                continue;
            }

            if (entry.Length > remaining) throw new InvalidDataException("압축 해제 용량 제한을 넘었습니다.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var source = entry.Open();
            using var output = new FileStream(path, FileMode.CreateNew);
            long written = 0;
            int count;
            while ((count = source.Read(buffer)) != 0)
            {
                written += count;
                if (written > entry.Length) throw new InvalidDataException("ZIP 파일 크기가 올바르지 않습니다.");
                output.Write(buffer, 0, count);
            }
            if (written != entry.Length) throw new InvalidDataException("ZIP 파일이 불완전합니다.");
            remaining -= written;
        }
    }

    internal static void CopyPackage(string source, string destination)
    {
        var inventory = Inventory(source);
        Directory.CreateDirectory(destination);
        foreach (var name in inventory.Files.Append(ManifestName))
        {
            var target = Inside(destination, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Inside(source, name), target);
        }
    }

    internal static void EnsurePlainDirectory(string path)
    {
        for (DirectoryInfo? current = new(path); current is not null; current = current.Parent)
        {
            if (!current.Exists || (current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ManualUpdateException("폴더나 상위 경로에 링크가 있거나 접근할 수 없습니다.");
        }
    }

    internal static string Inside(string root, string name)
    {
        foreach (var segment in name.Split('/'))
        {
            if (segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' ') ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                Regex.IsMatch(segment.Split('.')[0].TrimEnd(), @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)$", RegexOptions.IgnoreCase))
                throw new InvalidDataException("안전하지 않은 배포 파일 경로입니다.");
        }
        var path = Path.GetFullPath(Path.Combine(root, name));
        if (!IsInside(root, path)) throw new InvalidDataException("파일 경로가 배포 폴더를 벗어납니다.");
        return path;
    }

    internal static bool IsInside(string root, string path) =>
        path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void RequirePackageFiles(IEnumerable<string> names)
    {
        if (RequiredFiles.Except(names, StringComparer.OrdinalIgnoreCase).Any())
            throw new ManualUpdateException("필수 DayBox 배포 파일이 누락되었습니다.");
    }

    private static void RequireManagedVersion(string root, Version expected)
    {
        var assembly = AssemblyName.GetAssemblyName(Path.Combine(root, "DayBox.dll"));
        var expectedAssemblyVersion = expected.Revision < 0
            ? new Version(expected.Major, expected.Minor, expected.Build, 0) : expected;
        if (assembly.Name != "DayBox" || assembly.Version != expectedAssemblyVersion)
            throw new InvalidDataException("DayBox 실행 파일과 앱 DLL의 버전이 일치하지 않습니다.");
    }

    private static (HashSet<string> Files, HashSet<string> Directories) Inventory(string root)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var folder))
        {
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0 || files.Count + directories.Count >= MaxEntries)
                    throw new ManualUpdateException("배포 폴더에 링크가 있거나 파일 수가 너무 많습니다.");
                var name = Path.GetRelativePath(root, entry.FullName).Replace(Path.DirectorySeparatorChar, '/');
                if (entry is DirectoryInfo)
                {
                    directories.Add(name);
                    pending.Push(entry.FullName);
                }
                else if (!name.Equals(ManifestName, StringComparison.OrdinalIgnoreCase)) files.Add(name);
            }
        }
        return (files, directories);
    }

    private static IEnumerable<string> ParentNames(string name)
    {
        var slash = name.LastIndexOf('/');
        while (slash >= 0)
        {
            yield return name[..slash];
            slash = name.LastIndexOf('/', slash - 1);
        }
    }

    private sealed record Manifest(int Format, string Version, SortedDictionary<string, string> Files);
}

internal sealed class ManualUpdateException(string message) : IOException(message);
