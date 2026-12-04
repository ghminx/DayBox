using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DayBox;

internal sealed record HomeAssistantEntity(string Id, string State, JsonElement Attributes)
{
    public string Domain => Id[..Id.IndexOf('.')];
    public string Name => Text("friendly_name") ?? Id;
    public string? Text(string key) => Find(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    public double? Number(string key) => Find(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var n) && double.IsFinite(n) ? n : null;
    public string[] Options(string key) => Find(key, out var value) && value.ValueKind == JsonValueKind.Array
        ? value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!).ToArray() : [];
    private bool Find(string key, out JsonElement value)
    {
        value = default;
        return Attributes.ValueKind == JsonValueKind.Object && Attributes.TryGetProperty(key, out value);
    }
}

internal sealed record HomeAssistantEntityRegistration(string? DeviceId, bool IsSystem, bool IsSecondary, string? Platform);

internal sealed record HomeAssistantDeviceRegistry(
    Dictionary<string, HomeAssistantEntityRegistration> Entities,
    Dictionary<string, string>? DeviceNames);

internal sealed class HomeAssistantClient
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(8) };
    private static readonly HttpClient LocalHttp = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds(8) };
    internal Uri BaseUri { get; }
    internal string Token { get; }
    private HttpClient Transport => BaseUri.Scheme == "http" ? LocalHttp : Http;

    private HomeAssistantClient(Uri address, string token) => (BaseUri, Token) = (address, token);

    internal static HomeAssistantClient FromInput(string address, string token)
    {
        var uri = ParseAddress(address);
        var trimmed = token.Trim();
        if (trimmed.Length is 0 or > 4096 || trimmed.Any(c => c < '!' || c > '~'))
            throw new InvalidDataException("Home Assistant의 장기 액세스 토큰을 입력하세요.");
        return new(uri, trimmed);
    }

    internal static Uri ParseAddress(string address)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException("Home Assistant의 HTTP 또는 HTTPS 서버 주소를 입력하세요.");
        if (uri.Scheme == "http")
        {
            if (uri.IdnHost == "localhost") uri = new UriBuilder(uri) { Host = "127.0.0.1" }.Uri;
            if (!IPAddress.TryParse(uri.DnsSafeHost, out var ip) || !IPAddress.IsLoopback(ip))
                throw new InvalidDataException("다른 기기의 Home Assistant에는 HTTPS 주소를 사용하세요.");
        }
        return new Uri(uri.AbsoluteUri.TrimEnd('/') + '/');
    }

    internal Uri Page(string route) => new(BaseUri, route);

    internal Uri DevicesPage => Page("config/devices/dashboard");
    internal Uri LocalThingsInstallPage => Page("_my_redirect/marketplace_repository?owner=mbillow&repository=localthings&category=integration");
    internal Uri LocalThingsRegistrationPage => Page("config/integrations/dashboard/add?domain=localthings");
    internal Uri MiniBigInstallPage => Page("_my_redirect/marketplace_repository?owner=eigger&repository=hass-minibig&category=integration");
    internal Uri MiniBigRegistrationPage => Page("config/integrations/dashboard/add?domain=minibig");

    internal async Task<Dictionary<string, HomeAssistantEntity>> ReadAsync(CancellationToken token = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/states", null, token);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
        if (body.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Home Assistant의 기기 목록 형식이 올바르지 않습니다.");
        var entities = new Dictionary<string, HomeAssistantEntity>(StringComparer.Ordinal);
        foreach (var item in body.RootElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("entity_id", out var idValue) ||
                idValue.ValueKind != JsonValueKind.String || idValue.GetString() is not { } id || !HomeAssistantTile.IsEntityId(id) ||
                !item.TryGetProperty("state", out var state) || state.ValueKind != JsonValueKind.String) continue;
            item.TryGetProperty("attributes", out var attributes);
            entities[id] = new(id, state.GetString()!, attributes.ValueKind == JsonValueKind.Object ? attributes.Clone() : default);
        }
        return entities;
    }

    internal async Task<HomeAssistantDeviceRegistry> ReadDeviceRegistryAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(Http.Timeout);
        var ct = deadline.Token;
        using var socket = new ClientWebSocket();
        var uri = new UriBuilder(Page("api/websocket")) { Scheme = BaseUri.Scheme == "https" ? "wss" : "ws" };
        await socket.ConnectAsync(uri.Uri, Transport, ct);
        using var hello = await ReadMessage();
        if (Text(hello.RootElement, "type") != "auth_required")
            throw new InvalidDataException("Home Assistant 기기 분류 연결이 올바르지 않습니다.");
        await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { type = "auth", access_token = Token }),
            WebSocketMessageType.Text, true, ct);
        using var auth = await ReadMessage();
        if (Text(auth.RootElement, "type") != "auth_ok")
            throw new InvalidDataException("Home Assistant 기기 분류 인증에 실패했습니다.");

        using var reply = await Request(1, "config/entity_registry/list_for_display");
        var result = Result(reply, 1);
        if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("entities", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Home Assistant 기기 분류를 읽을 수 없습니다.");

        var registrations = new Dictionary<string, HomeAssistantEntityRegistration>(StringComparer.Ordinal);
        foreach (var entry in entries.EnumerateArray())
        {
            if (Text(entry, "ei") is not { } entityId) continue;
            var secondary = (entry.TryGetProperty("ec", out var category) && category.ValueKind == JsonValueKind.Number) ||
                (entry.TryGetProperty("hb", out var hidden) && hidden.ValueKind == JsonValueKind.True);
            var platform = Text(entry, "pl");
            var system = platform is "hassio" or "backup" ||
                platform == "marketplace" && entityId.StartsWith("update.", StringComparison.Ordinal);
            registrations[entityId] = new(Text(entry, "di"), system, secondary, platform);
        }

        try
        {
            using var devicesReply = await Request(2, "config/device_registry/list");
            var devices = Result(devicesReply, 2);
            if (devices.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Home Assistant 기기 이름을 읽을 수 없습니다.");
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            var bluetoothProxies = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in devices.EnumerateArray())
            {
                if (Text(entry, "id") is not { } id) continue;
                var name = Text(entry, "name_by_user") ?? Text(entry, "name");
                if (!string.IsNullOrWhiteSpace(name)) names[id] = name;
                if (Text(entry, "manufacturer") == "yuzi" && Text(entry, "model") == "btproxy") bluetoothProxies.Add(id);
            }
            foreach (var (entityId, registration) in registrations.Where(item =>
                item.Value.DeviceId is { } id && bluetoothProxies.Contains(id)).ToArray())
                registrations[entityId] = registration with { IsSystem = true };
            return new(registrations, names);
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is (WebSocketException or OperationCanceledException or IOException or InvalidDataException or JsonException))
        {
            return new(registrations, null);
        }

        async Task<JsonDocument> Request(int id, string type)
        {
            await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { id, type }), WebSocketMessageType.Text, true, ct);
            return await ReadMessage();
        }

        static JsonElement Result(JsonDocument reply, int requestId)
        {
            var root = reply.RootElement;
            if (Text(root, "type") == "result" && root.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number &&
                id.TryGetInt32(out var value) && value == requestId && root.TryGetProperty("result", out var result)) return result;
            throw new InvalidDataException("Home Assistant 기기 분류를 읽을 수 없습니다.");
        }

        static string? Text(JsonElement value, string property) =>
            value.ValueKind == JsonValueKind.Object && value.TryGetProperty(property, out var field) &&
            field.ValueKind == JsonValueKind.String ? field.GetString() : null;

        async Task<JsonDocument> ReadMessage()
        {
            const int maxBytes = 8 * 1024 * 1024;
            using var message = new MemoryStream();
            var buffer = new byte[8192];
            while (true)
            {
                var part = await socket.ReceiveAsync(buffer.AsMemory(), ct);
                if (part.MessageType != WebSocketMessageType.Text || message.Length + part.Count > maxBytes)
                    throw new InvalidDataException("Home Assistant 기기 분류 응답이 올바르지 않습니다.");
                message.Write(buffer, 0, part.Count);
                if (part.EndOfMessage) return JsonDocument.Parse(message.GetBuffer().AsMemory(0, (int)message.Length));
            }
        }
    }

    internal async Task ActAsync(HomeAssistantEntity entity, string action, object? value, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?> { ["entity_id"] = entity.Id };
        var service = action switch
        {
            "on" when entity.Domain is "light" or "switch" or "fan" or "humidifier" or "climate" => "turn_on",
            "off" when entity.Domain is "light" or "switch" or "fan" or "humidifier" or "climate" => "turn_off",
            "brightness" when entity.Domain == "light" && value is int brightness && brightness is >= 1 and <= 100 => "turn_on",
            "temperature" when entity.Domain == "climate" && value is double temperature && double.IsFinite(temperature) => "set_temperature",
            "mode" when entity.Domain == "climate" && value is string mode && entity.Options("hvac_modes").Contains(mode) => "set_hvac_mode",
            "fan" when entity.Domain == "climate" && value is string fan && entity.Options("fan_modes").Contains(fan) => "set_fan_mode",
            "option" when entity.Domain == "select" && value is string option && entity.Options("options").Contains(option) => "select_option",
            _ => throw new InvalidDataException("이 기기에서 지원하는 조작이 아닙니다.")
        };
        var field = action switch { "brightness" => "brightness_pct", "mode" => "hvac_mode", "fan" => "fan_mode", _ => action };
        if (value is not null) parameters[field] = value;
        using var response = await SendAsync(HttpMethod.Post, $"api/services/{entity.Domain}/{service}", parameters, token);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string route, object? body, CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, Page(route));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        if (body is not null) request.Content = JsonContent.Create(body);
        var response = await Transport.SendAsync(request, token);
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Home Assistant에서 토큰을 거부했습니다.",
                HttpStatusCode.Forbidden => "Home Assistant 계정에 필요한 권한이 없습니다.",
                _ => $"Home Assistant 요청이 실패했습니다 ({(int)response.StatusCode})."
            };
            throw new InvalidDataException(message);
        }
    }

    internal static HomeAssistantClient? Load(string path)
    {
        if (!File.Exists(path)) return null;
        var decoded = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        var options = JsonSerializer.Deserialize<string[]>(decoded);
        return options is [var address, var token] ? FromInput(address, token) : null;
    }

    internal void Save(string path)
    {
        var bytes = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(new[] { BaseUri.AbsoluteUri, Token }), null,
            DataProtectionScope.CurrentUser);
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }
}
