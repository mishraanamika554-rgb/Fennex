using System.ComponentModel.DataAnnotations;

namespace RigApi.Models;

/// <summary>Row of dbo.CustomerRigInformation (saare times IST).</summary>
public class CustomerRig
{
    public int Id { get; set; }
    public int? SharePointItemId { get; set; }
    public string CompanyName { get; set; } = "";
    public string? Address { get; set; }
    public int? NumberOfRigs { get; set; }
    public int? NumberOfJackUps { get; set; }
    public int? NumberOfModus { get; set; }
    public string? SiteUrl { get; set; }
    public DateTime? CreatedIst { get; set; }
    public string? CreatedByName { get; set; }
    public string? CreatedByEmail { get; set; }
    public DateTime? SharePointModifiedIst { get; set; }
    public string? ModifiedByName { get; set; }
    public string? ModifiedByEmail { get; set; }
    public DateTime LastSyncedIst { get; set; }
    public string Flag { get; set; } = "C";   // C = naya, U = update hua, D = deleted
}

/// <summary>Payload for POST and PUT.</summary>
public class CustomerRigRequest : IValidatableObject
{
    [Required(ErrorMessage = "companyName is required and cannot be blank.")]
    [StringLength(255, MinimumLength = 1, ErrorMessage = "companyName must be between 1 and 255 characters.")]
    public string CompanyName { get; set; } = "";

    [StringLength(1000, ErrorMessage = "address can be at most 1000 characters.")]
    public string? Address { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "numberOfRigs must be a whole number, 0 or more.")]
    public int? NumberOfRigs { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "numberOfJackUps must be a whole number, 0 or more.")]
    public int? NumberOfJackUps { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "numberOfModus must be a whole number, 0 or more.")]
    public int? NumberOfModus { get; set; }

    [StringLength(2048, ErrorMessage = "siteUrl can be at most 2048 characters.")]
    public string? SiteUrl { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(CompanyName))
        {
            yield return new ValidationResult(
                "companyName is required and cannot be blank.",
                new[] { nameof(CompanyName) });
        }

        if (!string.IsNullOrWhiteSpace(SiteUrl) &&
            !(Uri.TryCreate(SiteUrl.Trim(), UriKind.Absolute, out var uri) &&
              (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
        {
            yield return new ValidationResult(
                "siteUrl must be a valid link starting with http:// or https://",
                new[] { nameof(SiteUrl) });
        }
    }
}