using Microsoft.AspNetCore.Authorization;

namespace QuotesApi.Authorization;

/// <summary>
/// "The caller created this quote." It can't be checked from token claims alone,
/// because the owner is stored with the quote, so QuoteOwnerHandler checks it.
/// </summary>
public sealed class QuoteOwnerRequirement : IAuthorizationRequirement;
