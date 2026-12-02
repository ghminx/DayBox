using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using DayBox;

internal static class PortableUpdateTests
{
    internal static async Task VerifyAsync()
    {
        var current = new Version(0, 2, 0);
        var bytes = new byte[] { 10, 20, 30 };
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var entries = new[]
        {
            Row("0.2.0", hash), Row("0.10.0", hash, preview: true), Row("0.9.0", hash),
            Row("2.0.0", hash, draft: true), Row("0.1.0", hash)
        };
        using var currentJson = JsonDocument.Parse(JsonSerializer.Serialize(new[] { entries[0], entries[^1] }));
        Require(PortableUpdateFeed.SelectRelease(currentJson.RootElement, current) is null, "Same and older releases");
        using var releases = JsonDocument.Parse(JsonSerializer.Serialize(entries));
        var available = PortableUpdateFeed.SelectRelease(releases.RootElement, current);
        Require(available is { Preview: true, Download: not null } && available.Version == new Version(0, 10, 0),
            "Numeric release order, preview inclusion, draft exclusion");
        using var manualJson = JsonDocument.Parse(JsonSerializer.Serialize(new[] { Row("1.0.0", ""), entries[1] }));
        Require(PortableUpdateFeed.SelectRelease(manualJson.RootElement, current) is { Download: null, Size: 0 },
            "A newer package without a GitHub digest is manual");

        var root = Path.Combine(Path.GetTempPath(), $"DayBox.Update.Tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            using var goodClient = new HttpClient(new Reply(_ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new ByteArrayContent(bytes) }));
            var downloaded = Path.Combine(root, "good.zip");
            await new PortableUpdateFeed(goodClient).DownloadAsync(available!, downloaded, CancellationToken.None);
            Require(File.ReadAllBytes(downloaded).SequenceEqual(bytes), "Exact SHA-256 and length accepted");
            using var malformedClient = new HttpClient(new Reply(_ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("[{}]") }));
            await RejectAsync<InvalidDataException>(() => new PortableUpdateFeed(malformedClient).CheckAsync(current, CancellationToken.None));
            await RejectAsync<InvalidDataException>(() => new PortableUpdateFeed(goodClient).DownloadAsync(
                available! with { Sha256 = new string('0', 64) }, Path.Combine(root, "tampered.zip"), CancellationToken.None));

            using var redirectedClient = new HttpClient(new Reply(_ => new HttpResponseMessage(HttpStatusCode.Redirect)
            { Headers = { Location = new Uri("https://example.com/update.zip") } }));
            await RejectAsync<InvalidDataException>(() => new PortableUpdateFeed(redirectedClient).DownloadAsync(
                available!, Path.Combine(root, "redirect.zip"), CancellationToken.None));

            var archivePath = Path.Combine(root, "bad-path.zip");
            foreach (var unsafePath in new[] { "../outside.txt", "C:/outside.txt", "Assets/item.txt:alternate", "AUX.txt" })
            {
                using (var zip = ZipFile.Open(archivePath, ZipArchiveMode.Create))
                using (var writer = new StreamWriter(zip.CreateEntry(unsafePath).Open())) writer.Write("blocked");
                await RejectAsync<InvalidDataException>(() => Task.Run(() => PortableUpdatePackage.Extract(archivePath, Path.Combine(root, "extract"))));
                File.Delete(archivePath);
            }
            Require(!File.Exists(Path.Combine(root, "outside.txt")), "Traversal did not escape extraction");
        }
        finally { Directory.Delete(root, recursive: true); }
        Console.WriteLine("PASS 업데이트 버전 선택, 프리뷰·초안·해시 조건, SHA-256 변조, 외부 리디렉션, ZIP 경로 제한");
    }

    private static object Row(string version, string hash, bool draft = false, bool preview = false) => new
    {
        tag_name = $"v{version}", draft, prerelease = preview,
        assets = new[]
        {
            new
            {
                name = $"DayBox-{version}-win-x64.zip", state = "uploaded", size = 3, digest = $"sha256:{hash}",
                browser_download_url = $"https://github.com/ghminx/DayBox/releases/download/v{version}/DayBox-{version}-win-x64.zip"
            }
        }
    };

    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    private static async Task RejectAsync<T>(Func<Task> run) where T : Exception
    {
        try { await run(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private sealed class Reply(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(reply(request));
    }
}
