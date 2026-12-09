using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Extensions;
using Xunit;

namespace QuotesApi.Tests;

public class AuthSchemeSelectionTests
{
    private const string EntraIssuer = "https://login.microsoftonline.com/tenant-id/v2.0";

    [Fact]
    public void EntraIssuedTokenGoesToEntraScheme()
    {
        var header = "Bearer " + Token(EntraIssuer);

        Assert.Equal(AuthSchemes.Entra, AuthServiceCollectionExtensions.SelectScheme(header, EntraIssuer));
    }

    [Theory]
    [InlineData("QuotesApi")]                                                  // our own issuer
    [InlineData("https://login.microsoftonline.com/other-tenant/v2.0")]        // another tenant
    [InlineData("https://sts.windows.net/tenant-id/")]                         // v1 token
    public void OtherIssuersGoToInternalScheme(string issuer)
    {
        var header = "Bearer " + Token(issuer);

        Assert.Equal(AuthSchemes.Internal, AuthServiceCollectionExtensions.SelectScheme(header, EntraIssuer));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Basic dXNlcjpwYXNz")]
    [InlineData("Bearer not-a-jwt")]
    [InlineData("Bearer aaa.bbb.ccc")]
    public void MissingOrMalformedTokensGoToInternalScheme(string? header)
    {
        Assert.Equal(AuthSchemes.Internal, AuthServiceCollectionExtensions.SelectScheme(header, EntraIssuer));
    }

    // Unsigned: the selector only reads "iss"; signature checks belong to the chosen scheme.
    private static string Token(string issuer) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Expires = DateTime.UtcNow.AddMinutes(5)
        });
}
