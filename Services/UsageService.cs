using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using ClaudeUsageHUD.Models;

namespace ClaudeUsageHUD.Services;

/// <summary>
/// Claude Code'un kendi kullandığı, dokümante olmayan GET /api/oauth/usage uç noktasını
/// Claude Code'un yerel oturum dosyalarındaki access token ile çağırır. Token'ı biz
/// yenilemiyoruz - Claude Code çalıştıkça kendisi yeniliyor, bu araç sadece okuyor.
/// </summary>
public class UsageService
{
    private static readonly string CredentialsPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", ".credentials.json");

    private static readonly string ClaudeJsonPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude.json");

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<UsageSnapshot> FetchAsync(CancellationToken ct = default)
    {
        var (accessToken, subscriptionType) = ReadCredentials();
        var account = ReadAccountInfo(subscriptionType);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/api/oauth/usage");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new UsageFetchException($"Ağ hatası: {ex.Message}");
        }

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UsageFetchException("Oturum süresi dolmuş — Claude Code'u bir kez çalıştır");

        if (!response.IsSuccessStatusCode)
            throw new UsageFetchException($"API hatası: {(int)response.StatusCode}");

        var body = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        return new UsageSnapshot(
            account,
            ParseWindow(root, "five_hour"),
            ParseWindow(root, "seven_day"),
            DateTimeOffset.Now);
    }

    private static (string AccessToken, string? SubscriptionType) ReadCredentials()
    {
        if (!File.Exists(CredentialsPath))
            throw new UsageFetchException("Claude Code oturum dosyası bulunamadı — önce Claude Code'a giriş yap");

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(CredentialsPath));
            var oauth = doc.RootElement.GetProperty("claudeAiOauth");
            var token = oauth.GetProperty("accessToken").GetString();
            var subscriptionType = oauth.TryGetProperty("subscriptionType", out var s) ? s.GetString() : null;

            if (string.IsNullOrEmpty(token))
                throw new UsageFetchException("Oturum dosyasında access token yok");

            return (token, subscriptionType);
        }
        catch (UsageFetchException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new UsageFetchException($"Oturum dosyası okunamadı: {ex.Message}");
        }
    }

    private static AccountInfo ReadAccountInfo(string? subscriptionType)
    {
        try
        {
            if (!File.Exists(ClaudeJsonPath))
                return new AccountInfo(null, null, null, null, subscriptionType);

            using var doc = JsonDocument.Parse(File.ReadAllText(ClaudeJsonPath));
            if (!doc.RootElement.TryGetProperty("oauthAccount", out var acc) || acc.ValueKind != JsonValueKind.Object)
                return new AccountInfo(null, null, null, null, subscriptionType);

            string? Get(string name) => acc.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            return new AccountInfo(
                Get("displayName") ?? Get("fullName"),
                Get("emailAddress"),
                Get("organizationName"),
                Get("seatTier"),
                subscriptionType);
        }
        catch
        {
            return new AccountInfo(null, null, null, null, subscriptionType);
        }
    }

    private static UsageWindow? ParseWindow(JsonElement root, string key)
    {
        if (!root.TryGetProperty(key, out var el) || el.ValueKind != JsonValueKind.Object)
            return null;

        double? utilization = el.TryGetProperty("utilization", out var u) && u.ValueKind == JsonValueKind.Number
            ? u.GetDouble()
            : null;

        DateTimeOffset? resetsAt = el.TryGetProperty("resets_at", out var r) && r.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(r.GetString(), out var dt)
                ? dt
                : null;

        return new UsageWindow(utilization, resetsAt);
    }
}
