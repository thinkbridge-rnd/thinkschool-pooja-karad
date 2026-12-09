using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Quotes.Tests.Integration;

// Every test creates its own factory (fresh app + its own new database on the shared
// SQL Server container) and its own HttpClient. Nothing is shared between tests.
[Collection(SqlServerCollection.Name)]
public class QuoteEndpointsTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task GetQuotes_AfterCreatingTwo_Returns200WithBoth()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        await Api.CreateQuoteAsync(client, tokens.AccessToken, "First");
        await Api.CreateQuoteAsync(client, tokens.AccessToken, "Second");

        // Act
        var response = await client.GetAsync("/api/quotes?page=1&size=10");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("totalCount").GetInt32().Should().Be(2);
        body.GetProperty("items").EnumerateArray().Select(q => q.GetProperty("text").GetString())
            .Should().Equal("First", "Second");
    }

    [Fact]
    public async Task GetQuotes_InvalidPaging_Returns400ValidationProblemDetails()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/quotes?page=0&size=500");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        problem!.Errors.Keys.Should().BeEquivalentTo(["page", "size"]);
    }

    [Fact]
    public async Task PostQuote_WithToken_Returns201StampedByFakeClock()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var fixedTime = new DateTimeOffset(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);
        factory.Clock.UtcNow = fixedTime;

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post, "/api/quotes",
            tokens.AccessToken, new { author = "Seneca", text = "Luck is preparation." }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var quote = await response.Content.ReadFromJsonAsync<JsonElement>();
        response.Headers.Location!.ToString().Should().Be($"/api/quotes/{quote.GetProperty("id").GetInt32()}");
        quote.GetProperty("createdAt").GetDateTime().Should().Be(fixedTime.UtcDateTime);
        quote.GetProperty("createdBy").GetString().Should().Be("1");
    }

    [Fact]
    public async Task PostQuote_WithoutToken_Returns401()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post, "/api/quotes",
            accessToken: null, new { author = "Seneca", text = "No token" }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostQuote_EmptyAuthor_Returns400ValidationProblemDetails()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post, "/api/quotes",
            tokens.AccessToken, new { author = "", text = "Luck is preparation." }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        problem!.Errors.Should().ContainKey("Author");
    }

    [Fact]
    public async Task PostQuote_TextLongerThan1000_Returns400ProblemDetails()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post, "/api/quotes",
            tokens.AccessToken, new { author = "Seneca", text = new string('t', 1001) }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.Should().Be("Invalid quote.");
        problem.Detail.Should().Contain("Text must be between 1 and 1000 characters");
    }

    [Fact]
    public async Task GetQuoteById_ExistingAndMissing_Returns200Then404()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var id = await Api.CreateQuoteAsync(client, tokens.AccessToken);

        // Act
        var existing = await client.GetAsync($"/api/quotes/{id}");
        var missing = await client.GetAsync("/api/quotes/99999");

        // Assert
        existing.StatusCode.Should().Be(HttpStatusCode.OK);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteQuote_OwnQuote_Returns204AndHidesIt()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var id = await Api.CreateQuoteAsync(client, tokens.AccessToken);

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Delete, $"/api/quotes/{id}", tokens.AccessToken));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/quotes/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteQuote_SomeoneElsesQuote_Returns403AndKeepsIt()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var demo = await Api.LoginAsDemoUserAsync(client);
        var id = await Api.CreateQuoteAsync(client, demo.AccessToken);
        var otherUser = Api.TokenForOtherUser("user-bob");

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Delete, $"/api/quotes/{id}", otherUser));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"/api/quotes/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
