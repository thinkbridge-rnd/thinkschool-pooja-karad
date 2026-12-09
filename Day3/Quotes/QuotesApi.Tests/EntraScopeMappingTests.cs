using System.Security.Claims;
using QuotesApi.Extensions;
using Xunit;

namespace QuotesApi.Tests;

// Entra sends delegated scopes in "scp"; the policies check "scope". This mapping is
// what lets SPA users (Entra tokens) pass the same policies as internal callers.
public class EntraScopeMappingTests
{
    [Theory]
    [InlineData("Quotes.ReadWrite")]
    [InlineData("User.Read Quotes.ReadWrite")]
    public void Quotes_ReadWrite_grants_quotes_write(string scp)
    {
        var user = Principal(new Claim("scp", scp));

        AuthServiceCollectionExtensions.AddInternalScopes(user);

        Assert.True(user.HasClaim("scope", "quotes.write"));
    }

    [Theory]
    [InlineData("User.Read")]
    [InlineData("quotes.readwrite")]   // scope names are case-sensitive
    [InlineData("")]
    public void Other_scopes_grant_nothing(string scp)
    {
        var user = Principal(new Claim("scp", scp));

        AuthServiceCollectionExtensions.AddInternalScopes(user);

        Assert.False(user.HasClaim(claim => claim.Type == "scope"));
    }

    [Fact]
    public void Token_without_scp_grants_nothing()
    {
        var user = Principal();

        AuthServiceCollectionExtensions.AddInternalScopes(user);

        Assert.False(user.HasClaim(claim => claim.Type == "scope"));
    }

    [Fact]
    public void Mapping_twice_adds_the_scope_once()
    {
        var user = Principal(new Claim("scp", "Quotes.ReadWrite"));

        AuthServiceCollectionExtensions.AddInternalScopes(user);
        AuthServiceCollectionExtensions.AddInternalScopes(user);

        Assert.Single(user.FindAll("scope"));
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "Entra"));
}
