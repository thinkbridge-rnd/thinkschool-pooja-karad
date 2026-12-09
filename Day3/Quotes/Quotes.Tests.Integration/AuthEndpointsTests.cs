using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Quotes.Tests.Integration;

[Collection(SqlServerCollection.Name)]
public class AuthEndpointsTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Login_CorrectPassword_Returns200WithTokens()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = QuotesApiFactory.DemoEmail, password = QuotesApiFactory.DemoPassword });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
        body.GetProperty("refresh_token").GetString().Should().NotBeNullOrEmpty();
        body.GetProperty("expires_in").GetInt32().Should().Be(15 * 60);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = QuotesApiFactory.DemoEmail, password = "wrong-password" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_ReusingRotatedToken_Returns200Then401()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);

        // Act
        var first = await client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = tokens.RefreshToken });
        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = tokens.RefreshToken });

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_ThenRefresh_Returns204Then401()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);

        // Act
        var logout = await client.PostAsJsonAsync("/api/auth/logout", new { refresh_token = tokens.RefreshToken });
        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = tokens.RefreshToken });

        // Assert
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostQuote_TokenIssuedAnHourAgo_Returns401()
    {
        // Arrange: the fake clock makes the app sign a token as if it were an hour ago,
        // so its 15-minute lifetime has already ended.
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        factory.Clock.UtcNow = DateTimeOffset.UtcNow.AddHours(-1);
        var tokens = await Api.LoginAsDemoUserAsync(client);

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post, "/api/quotes",
            tokens.AccessToken, new { author = "Seneca", text = "Too late" }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Contain("The token expired");
    }
}
