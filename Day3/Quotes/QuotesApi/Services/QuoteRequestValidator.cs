using System.ComponentModel.DataAnnotations;
using QuotesApi.Extensions;

namespace QuotesApi.Services;

/// <summary>
/// Stateless validator, registered as transient: a new instance each time it is resolved.
/// </summary>
public sealed class QuoteRequestValidator : IQuoteRequestValidator
{
    public Dictionary<string, string[]> Validate(CreateQuoteRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var validationResults = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true);

        if (isValid)
            return errors;

        foreach (var error in validationResults)
        {
            var member = error.MemberNames.FirstOrDefault()
                ?? "request";

            errors[member] = [error.ErrorMessage ?? "Invalid value."];
        }

        return errors;
    }
}
