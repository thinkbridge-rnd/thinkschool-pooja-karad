using System.ComponentModel.DataAnnotations;

namespace QuotesApi.Options;

/// <summary>
/// Settings for trusting access tokens issued by Microsoft Entra ID, bound from the
/// "AzureAd" configuration section. These are identifiers, not secrets: the API only
/// validates tokens with Entra's public signing keys, so it needs no client secret.
/// </summary>
public sealed class EntraOptions
{
    public const string SectionName = "AzureAd";

    [Required]
    public string Instance { get; set; } = "https://login.microsoftonline.com/";

    [Required]
    public string TenantId { get; set; } = string.Empty;

    // The API's Application (client) ID. v2 access tokens use it as the audience.
    [Required]
    public string ClientId { get; set; } = string.Empty;

    // The Application ID URI, e.g. api://{client-id}.
    [Required]
    public string Audience { get; set; } = string.Empty;

    // Tokens from this tenant's v2 endpoint carry exactly this "iss" value.
    public string Authority => $"{Instance.TrimEnd('/')}/{TenantId}/v2.0";
}
