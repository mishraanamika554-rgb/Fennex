using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using HotSync.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HotSync.Services;

/// <summary>
/// Reads the SharePoint list through Microsoft Graph using app-only (client-credentials) auth.
/// </summary>
public sealed class SharePointGraphClient
{
    private const string GraphBase = "https://graph.microsoft.com/v1.0"; //Graph API base URL
    private static readonly string[] Scopes = { "https://graph.microsoft.com/.default" };//This requests the application permissions configured for Microsoft Graph.

    
    private const string FieldSelect = "Title,Address,NumberOfRigs,NumberOfJackUps,NumberOfModus,SiteUrl";

    private readonly HttpClient _http;
    private readonly SharePointOptions _opt;
    private readonly ILogger<SharePointGraphClient> _log;
    private readonly TokenCredential _credential;

    public SharePointGraphClient(HttpClient http, IOptions<SharePointOptions> opt, ILogger<SharePointGraphClient> log)
    {
        _http = http;
        _opt = opt.Value;
        _log = log;
        _credential = new ClientSecretCredential(_opt.TenantId, _opt.ClientId, _opt.ClientSecret);
    }

    public async Task<IReadOnlyList<RigItem>> GetItemsAsync(CancellationToken ct) //returns a collection of RigItem records.
    {
        await SetBearerTokenAsync(ct);

        var siteId = await GetSiteIdAsync(ct);
        var listSegment = Uri.EscapeDataString(_opt.ListName);

        string? url = $"{GraphBase}/sites/{siteId}/lists/{listSegment}/items" +
                      $"?$expand=fields($select={FieldSelect})&$top=500";

        var result = new List<RigItem>();

        while (!string.IsNullOrEmpty(url))
        {
            using var doc = await GetJsonAsync(url, ct);
            var root = doc.RootElement;

            foreach (var item in root.GetProperty("value").EnumerateArray())
            {
                result.Add(MapItem(item));
            }

            url = root.TryGetProperty("@odata.nextLink", out var next) ? next.GetString() : null;
        }

        _log.LogInformation("Fetched {Count} items from SharePoint list '{List}'.", result.Count, _opt.ListName);
        return result;
    }

    /// <summary>
    /// SitePath empty or "/"  -> root site        (https://tenant.sharepoint.com)
    /// SitePath "/sites/Name" -> that site        (https://tenant.sharepoint.com/sites/Name)
    /// </summary>
    private async Task<string> GetSiteIdAsync(CancellationToken ct)
    {
        var path = (_opt.SitePath ?? "").Trim();

        var url = (path == "" || path == "/")
            ? $"{GraphBase}/sites/{_opt.Hostname}?$select=id"
            : $"{GraphBase}/sites/{_opt.Hostname}:{(path.StartsWith('/') ? path : "/" + path)}?$select=id";

        using var doc = await GetJsonAsync(url, ct);
        return doc.RootElement.GetProperty("id").GetString()
               ?? throw new InvalidOperationException("Graph returned a site without an id.");
    }

    private async Task SetBearerTokenAsync(CancellationToken ct)
    {
        var token = await _credential.GetTokenAsync(new TokenRequestContext(Scopes), ct);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        // Simple retry for Graph throttling (429) / transient 503.
        for (var attempt = 1; ; attempt++)
        {
            using var response = await _http.GetAsync(url, ct);
            var status = (int)response.StatusCode;

            if ((status == 429 || status == 503) && attempt < 4)
            {
                var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2 * attempt);
                _log.LogWarning("Graph returned {Status}. Retrying in {Delay}s (attempt {Attempt}).",
                    status, delay.TotalSeconds, attempt);
                await Task.Delay(delay, ct);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                throw new HttpRequestException(
                    $"Graph request failed: {status} {response.ReasonPhrase}. {body}");
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            return JsonDocument.Parse(json);
        }
    }

    private static RigItem MapItem(JsonElement item)
    {
        var id = int.Parse(item.GetProperty("id").GetString()!);
        var fields = item.GetProperty("fields");

        DateTime? modified = null;
        if (item.TryGetProperty("lastModifiedDateTime", out var lm) && lm.ValueKind == JsonValueKind.String)
        {
            modified = lm.GetDateTime().ToUniversalTime();
        }

        DateTime? created = null;
        if (item.TryGetProperty("createdDateTime", out var cd) && cd.ValueKind == JsonValueKind.String)
        {
            created = cd.GetDateTime().ToUniversalTime();
        }

        var (createdName, createdEmail) = GetUser(item, "createdBy");
        var (modifiedName, modifiedEmail) = GetUser(item, "lastModifiedBy");

        return new RigItem(
            SharePointItemId: id,
            CompanyName: GetString(fields, "Title") ?? "(untitled)",
            Address: GetString(fields, "Address"),
            NumberOfRigs: GetInt(fields, "NumberOfRigs"),
            NumberOfJackUps: GetInt(fields, "NumberOfJackUps"),
            NumberOfModus: GetInt(fields, "NumberOfModus"),
            SiteUrl: GetHyperlink(fields, "SiteUrl"),
            CreatedUtc: created,
            CreatedByName: createdName,
            CreatedByEmail: createdEmail,
            ModifiedUtc: modified,
            ModifiedByName: modifiedName,
            ModifiedByEmail: modifiedEmail);
    }

    /// <summary>Graph item ke createdBy / lastModifiedBy se user ka naam aur email.</summary>
    private static (string? Name, string? Email) GetUser(JsonElement item, string property)
    {
        if (item.TryGetProperty(property, out var by) && by.ValueKind == JsonValueKind.Object
            && by.TryGetProperty("user", out var user) && user.ValueKind == JsonValueKind.Object)
        {
            var name = user.TryGetProperty("displayName", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            var email = user.TryGetProperty("email", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            return (name, email);
        }

        return (null, null);
    }

    private static string? GetString(JsonElement fields, string name) =>
        fields.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? GetInt(JsonElement fields, string name)
    {
        if (!fields.TryGetProperty(name, out var v)) return null;
        switch (v.ValueKind)
        {
            case JsonValueKind.Number:
                return (int)Math.Round(v.GetDouble());
            case JsonValueKind.String when double.TryParse(v.GetString(), out var d):
                return (int)Math.Round(d);
            default:
                return null;
        }
    }

    /// <summary>Hyperlink columns come back as { "Url": "...", "Description": "..." }.</summary>
    private static string? GetHyperlink(JsonElement fields, string name)
    {
        if (!fields.TryGetProperty(name, out var v)) return null;

        if (v.ValueKind == JsonValueKind.Object)
        {
            return v.TryGetProperty("Url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
        }

        return v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }
}