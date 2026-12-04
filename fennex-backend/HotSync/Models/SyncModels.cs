namespace HotSync.Models;

public sealed class SharePointOptions
{
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string Hostname { get; set; } = "";
    public string SitePath { get; set; } = "";
    public string ListName { get; set; } = "";
}

public sealed class SyncOptions
{
    //Used only with --watch
    public int IntervalMinutes { get; set; } = 15;
}

//One SharePoint list item
public sealed record RigItem(
    int SharePointItemId,
    string CompanyName,
    string? Address,
    int? NumberOfRigs,
    int? NumberOfJackUps,
    int? NumberOfModus,
    string? SiteUrl,
    DateTime? CreatedUtc,
    string? CreatedByName,
    string? CreatedByEmail,
    DateTime? ModifiedUtc,
    string? ModifiedByName,
    string? ModifiedByEmail);

public sealed record SyncResult(int Inserted, int Updated, int Deleted, int TotalFromSharePoint);
