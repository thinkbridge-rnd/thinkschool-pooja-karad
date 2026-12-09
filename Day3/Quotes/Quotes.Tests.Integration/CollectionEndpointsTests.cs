using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;

namespace Quotes.Tests.Integration;

[Collection(SqlServerCollection.Name)]
public class CollectionEndpointsTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task PostCollection_WithToken_Returns201OwnedByCaller()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);

        // Act: the body tries to set another owner; the token's user must win.
        var response = await client.SendAsync(Api.Request(HttpMethod.Post, "/api/collections",
            tokens.AccessToken, new { name = "Favourites", ownerId = "someone-else" }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var collection = await response.Content.ReadFromJsonAsync<JsonElement>();
        collection.GetProperty("ownerId").GetString().Should().Be("1");
        (await client.GetAsync(response.Headers.Location)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AddItem_ExistingQuote_Returns200StampedByFakeClock()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var quoteId = await Api.CreateQuoteAsync(client, tokens.AccessToken);
        var collectionId = await Api.CreateCollectionAsync(client, tokens.AccessToken);
        var fixedTime = new DateTimeOffset(2026, 12, 9, 11, 0, 0, TimeSpan.Zero);
        factory.Clock.UtcNow = fixedTime;

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post,
            $"/api/collections/{collectionId}/items", tokens.AccessToken, new { quoteId }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var item = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items")[0];
        item.GetProperty("quoteId").GetInt32().Should().Be(quoteId);
        item.GetProperty("addedAt").GetDateTime().Should().Be(fixedTime.UtcDateTime);
    }

    [Fact]
    public async Task AddItem_SameQuoteTwice_Returns400ProblemDetails()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var quoteId = await Api.CreateQuoteAsync(client, tokens.AccessToken);
        var collectionId = await Api.CreateCollectionAsync(client, tokens.AccessToken);
        await client.SendAsync(Api.Request(HttpMethod.Post,
            $"/api/collections/{collectionId}/items", tokens.AccessToken, new { quoteId }));

        // Act
        var response = await client.SendAsync(Api.Request(HttpMethod.Post,
            $"/api/collections/{collectionId}/items", tokens.AccessToken, new { quoteId }));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.Should().Be("Business rule violated.");
        problem.Detail.Should().Be($"Quote {quoteId} is already in this collection.");
    }

    [Fact]
    public async Task RemoveItemThenDeleteCollection_Owner_Returns200Then204()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var quoteId = await Api.CreateQuoteAsync(client, tokens.AccessToken);
        var collectionId = await Api.CreateCollectionAsync(client, tokens.AccessToken);
        await client.SendAsync(Api.Request(HttpMethod.Post,
            $"/api/collections/{collectionId}/items", tokens.AccessToken, new { quoteId }));

        // Act
        var removed = await client.SendAsync(Api.Request(HttpMethod.Delete,
            $"/api/collections/{collectionId}/items/{quoteId}", tokens.AccessToken));
        var deleted = await client.SendAsync(Api.Request(HttpMethod.Delete,
            $"/api/collections/{collectionId}", tokens.AccessToken));

        // Assert
        removed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await removed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").GetArrayLength().Should().Be(0);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/collections/{collectionId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetCollection_Missing_Returns404()
    {
        // Arrange
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/collections/99999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
