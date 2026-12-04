using System.Globalization;
using System.Text;
using RigApi.Models;

namespace RigApi.Services;


public sealed record ExportField(string Key, string Header, Func<CustomerRig, string?> Value, int Weight, bool IsNumber);

public static class ExportFields
{
    public const int MaxIds = 200;

    public static readonly IReadOnlyList<ExportField> All = new List<ExportField>
    {
        new("id", "ID", r => r.Id.ToString(CultureInfo.InvariantCulture), 4, true),
        new("sharePointItemId", "SharePoint ID", r => r.SharePointItemId?.ToString(CultureInfo.InvariantCulture), 6, true),
        new("companyName", "Company Name", r => r.CompanyName, 12, false),
        new("address", "Address", r => r.Address, 18, false),
        new("numberOfRigs", "Rigs", r => r.NumberOfRigs?.ToString(CultureInfo.InvariantCulture), 5, true),
        new("numberOfJackUps", "Jack Ups", r => r.NumberOfJackUps?.ToString(CultureInfo.InvariantCulture), 5, true),
        new("numberOfModus", "MODUs", r => r.NumberOfModus?.ToString(CultureInfo.InvariantCulture), 5, true),
        new("siteUrl", "Site URL", r => r.SiteUrl, 14, false),
        new("createdIst", "Created (IST)", r => FormatDate(r.CreatedIst), 9, false),
        new("createdByName", "Created By", r => r.CreatedByName, 8, false),
        new("createdByEmail", "Created By Email", r => r.CreatedByEmail, 12, false),
        new("sharePointModifiedIst", "SharePoint Modified (IST)", r => FormatDate(r.SharePointModifiedIst), 9, false),
        new("modifiedByName", "Modified By", r => r.ModifiedByName, 8, false),
        new("modifiedByEmail", "Modified By Email", r => r.ModifiedByEmail, 12, false),
        new("lastSyncedIst", "Last Synced (IST)", r => FormatDate(r.LastSyncedIst), 9, false),
        new("flag", "Flag", r => r.Flag, 4, false)
    };

    
    public static bool TryParseIds(string? raw, out List<int> ids, out string error)
    {
        ids = new List<int>();
        error = "";

        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var parts = raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var part in parts)
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            {
                error = $"'{part}' is not a valid id. ids must be positive whole numbers separated by commas, for example: 1,2,3";
                return false;
            }

            if (!ids.Contains(id))
            {
                ids.Add(id);
            }
        }

        if (ids.Count > MaxIds)
        {
            error = $"You can export at most {MaxIds} specific ids at a time. Leave ids empty to export everything.";
            return false;
        }

        return true;
    }

    
    public static bool TryParseFields(string? raw, out List<ExportField> fields, out string error)
    {
        fields = new List<ExportField>();
        error = "";

        if (string.IsNullOrWhiteSpace(raw))
        {
            fields.AddRange(All);
            return true;
        }

        var parts = raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var part in parts)
        {
            var match = All.FirstOrDefault(f => string.Equals(f.Key, part, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                error = $"Unknown field '{part}'. Allowed fields: {string.Join(", ", All.Select(f => f.Key))}";
                return false;
            }

            if (!fields.Contains(match))
            {
                fields.Add(match);
            }
        }

        if (fields.Count == 0)
        {
            error = "fields is empty. Leave it out to export all columns, or send names like: companyName,numberOfRigs";
            return false;
        }

        return true;
    }

    
    public static string CleanText(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        var sb = new StringBuilder(value.Length);

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];

            if (c == '\r' || c == '\n' || c == '\t')
            {
                sb.Append(' ');
            }
            else if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                sb.Append(c);
                sb.Append(value[i + 1]);
                i++;
            }
            else if ((c >= 0x20 && c <= 0xD7FF) || (c >= 0xE000 && c <= 0xFFFD))
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static string? FormatDate(DateTime? value) =>
        value?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}