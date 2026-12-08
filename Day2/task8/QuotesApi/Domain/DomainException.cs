namespace QuotesApi.Domain;

/// <summary>Thrown when an operation would break a business invariant.</summary>
public class DomainException(string message) : Exception(message);
