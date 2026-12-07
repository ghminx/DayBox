using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DayBox;

internal sealed record DayBoxRelease(Version Version, bool Preview, Uri Page, Uri? Download, long Size, string? Sha256);

internal sealed class PortableUpdateFeed(HttpClient client)
{
    private const string Repository = "https://github.com/ghminx/DayBox/releases/";
    private const string RepositoryApi = "https://api.github.com/repos/ghminx/DayBox/";
    private const long MaxZipSize = 350L * 1024 * 1024;

    internal static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DayBox-Update/1.0");
        return client;
    }

    internal async Task<DayBoxRelease?> CheckAsync(Version current, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        DayBoxRelease? latest = null;
        var token = timeout.Token;
        try
        {
            for (var page = 1; page <= 5; page++)
            {
                using var response = await client.GetAsync(
                    $"{RepositoryApi}releases?per_page=100&page={page}", HttpCompletionOption.ResponseHeadersRead, token);
                using var releases = await ReadJsonAsync(response, token);
                latest = SelectRelease(releases.RootElement, latest?.Version ?? current) ?? latest;
                if (releases.RootElement.GetArrayLength() < 100)
                {
                    try { return await FindTaggedReleaseAsync(current, latest, token) ?? latest; }
                    catch (HttpRequestException) when (latest is not null) { return latest; }
                    catch (OperationCanceledException) when (latest is not null && !cancellationToken.IsCancellationRequested) { return latest; }
                }
            }
            throw new InvalidDataException("릴리스 목록이 너무 큽니다.");
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException)
        { throw new InvalidDataException("GitHub 릴리스 응답 형식이 올바르지 않습니다.", ex); }
    }

    private async Task<DayBoxRelease?> FindTaggedReleaseAsync(Version current, DayBoxRelease? known, CancellationToken token)
    {
        // 공개 릴리스가 목록에 아직 없을 때 태그 단건 조회로 공개 여부 확인
        using var response = await client.GetAsync(
            RepositoryApi + "tags?per_page=100&page=1", HttpCompletionOption.ResponseHeadersRead, token);
        using var tags = await ReadJsonAsync(response, token);
        var versions = tags.RootElement.EnumerateArray().Select(row => ReadVersion(row.GetProperty("name").GetString()))
            .OfType<Version>().Where(version => version > current &&
                (known is null || version > known.Version || version == known.Version && known.Download is null))
            .Distinct().OrderDescending().Take(5);
        foreach (var version in versions)
        {
            using var release = await client.GetAsync(
                $"{RepositoryApi}releases/tags/v{version}", HttpCompletionOption.ResponseHeadersRead, token);
            if (release.StatusCode == HttpStatusCode.NotFound) continue;
            using var document = await ReadJsonAsync(release, token);
            if (ReadRelease(document.RootElement, current) is { } published && published.Version == version)
                return published;
        }
        return null;
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken token)
    {
        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(token);
        using var json = new MemoryStream();
        await CopyBoundedAsync(body, json, 4 * 1024 * 1024, token);
        json.Position = 0;
        return await JsonDocument.ParseAsync(json, cancellationToken: token);
    }

    private static Version? ReadVersion(string? tag) =>
        tag is not null && tag.StartsWith('v') && Version.TryParse(tag.AsSpan(1), out var version) &&
        version.Build >= 0 && version.Revision != 0 && tag == $"v{version}" ? version : null;

    internal static DayBoxRelease? SelectRelease(JsonElement releases, Version current)
    {
        DayBoxRelease? latest = null;
        foreach (var release in releases.EnumerateArray())
            latest = ReadRelease(release, latest?.Version ?? current) ?? latest;
        return latest;
    }

    private static DayBoxRelease? ReadRelease(JsonElement release, Version current)
    {
        if (release.GetProperty("draft").GetBoolean() ||
            ReadVersion(release.GetProperty("tag_name").GetString()) is not { } version || version <= current)
            return null;

        var tag = $"v{version}";
        var preview = release.GetProperty("prerelease").GetBoolean();
        var page = new Uri(Repository + "tag/" + tag);
        var filename = $"DayBox-{version}-win-x64.zip";
        var download = new Uri(Repository + $"download/{tag}/{filename}");
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != filename ||
                asset.GetProperty("state").GetString() != "uploaded" ||
                asset.GetProperty("browser_download_url").GetString() != download.AbsoluteUri ||
                !asset.TryGetProperty("digest", out var value) ||
                value.GetString() is not { Length: 71 } digest || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                !digest[7..].All(Uri.IsHexDigit) ||
                !asset.GetProperty("size").TryGetInt64(out var size) || size is <= 0 or > MaxZipSize)
                continue;
            return new(version, preview, page, download, size, digest[7..]);
        }
        return new(version, preview, page, null, 0, null);
    }

    internal async Task DownloadAsync(DayBoxRelease release, string path, CancellationToken cancellationToken)
    {
        if (release.Download is null || release.Sha256 is null || release.Size is <= 0 or > MaxZipSize)
            throw new InvalidDataException("GitHub에서 검증 가능한 ZIP을 찾지 못했습니다.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        var uri = release.Download;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
                uri.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException("공식 GitHub 다운로드 주소를 확인할 수 없습니다.");

            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is { } redirect)
            {
                uri = new Uri(uri, redirect);
                continue;
            }

            response.EnsureSuccessStatusCode();
            await using var body = await response.Content.ReadAsStreamAsync(timeout.Token);
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true);
            await CopyBoundedAsync(body, output, release.Size, timeout.Token);
            if (output.Length != release.Size) throw new InvalidDataException("ZIP의 크기가 GitHub 정보와 다릅니다.");
            output.Position = 0;
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(output, timeout.Token));
            if (!actual.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("ZIP의 SHA-256이 GitHub 정보와 다릅니다.");
            return;
        }
        throw new InvalidDataException("GitHub 다운로드 이동 횟수가 너무 많습니다.");
    }

    private static async Task CopyBoundedAsync(Stream source, Stream destination, long limit, CancellationToken token)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
        {
            total += read;
            if (total > limit) throw new InvalidDataException("GitHub 응답 크기가 허용 범위를 넘었습니다.");
            await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
        }
    }
}
