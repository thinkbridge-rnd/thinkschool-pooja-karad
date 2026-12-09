namespace QuotesApi.Authorization;

/// <summary>Policy names, so endpoints and Program.cs can't drift apart through a typo.</summary>
public static class Policies
{
    // Claim-based: the token must carry scope = quotes.write.
    public const string CanEditQuotes = "can-edit-quotes";

    // Custom requirement: only the user who created a quote may delete it.
    public const string CanDeleteOwnQuote = "can-delete-own-quote";
}
