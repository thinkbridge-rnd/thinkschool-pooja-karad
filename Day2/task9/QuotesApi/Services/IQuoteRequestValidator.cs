using QuotesApi.Extensions;

namespace QuotesApi.Services;

public interface IQuoteRequestValidator
{
    /// <summary>
    /// Returns validation errors keyed by field name; empty when the request is valid.
    /// </summary>
    Dictionary<string, string[]> Validate(CreateQuoteRequest request);
}
