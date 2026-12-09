using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace QuotesApi.Tests;

/// <summary>
/// The end-to-end auth matrix for every mutating endpoint:
/// anonymous → 401, authenticated without the right policy → 403, right policy → 2xx.
/// (Expired tokens: AuthTests and Expired_token_is_rejected_on_every_mutating_endpoint.
/// Revoked refresh chain: RefreshTokenTests.)
/// </summary>
public sealed class EndpointSecurityTests : IDisposable
{
    private const string Alice = "user-alice";
    private const string Bob = "user-bob";

    private static readonly string[] MutatingMethods = ["POST", "PUT", "PATCH", "DELETE"];

    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"quotes-endpoint-security-{Guid.NewGuid():N}.db");

    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public EndpointSecurityTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
            builder.UseSetting("Jwt:SigningKey", TestSettings.JwtSigningKey);
            builder.UseSetting("DemoUser:Email", TestSettings.DemoEmail);
            builder.UseSetting("DemoUser:Password", TestSettings.DemoPassword);
        });
        _client = _factory.CreateClient();
    }

    // Every mutating endpoint, as "METHOD route-pattern".
    private static readonly string[] MutatingEndpoints =
    [
        "POST /api/quotes",
        "DELETE /api/quotes/{id}",
        "POST /api/collections",
        "POST /api/collections/{id}/items",
        "DELETE /api/collections/{id}/items/{quoteId}",
        "DELETE /api/collections/{id}"
    ];

    // The ones that change an existing resource, so its owner matters.
    private static readonly string[] OwnedMutatingEndpoints =
    [
        "DELETE /api/quotes/{id}",
        "POST /api/collections/{id}/items",
        "DELETE /api/collections/{id}/items/{quoteId}",
        "DELETE /api/collections/{id}"
    ];

    public static TheoryData<string> Endpoints => new(MutatingEndpoints);

    public static TheoryData<string> OwnedEndpoints => new(OwnedMutatingEndpoints);

    // ---- Guard: a new endpoint can't ship without a policy ----

    [Fact]
    public void Every_mutating_endpoint_outside_auth_requires_a_named_policy()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods
                .Any(method => MutatingMethods.Contains(method)) == true)
            .ToList();

        var unprotected = endpoints
            .Where(endpoint => !(endpoint.RoutePattern.RawText ?? "").StartsWith("/api/auth/"))
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
                || !endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                    .Any(data => !string.IsNullOrEmpty(data.Policy)))
            .Select(endpoint => endpoint.DisplayName)
            .ToList();

        Assert.NotEmpty(endpoints);
        Assert.Empty(unprotected);
    }

    [Fact]
    public void The_endpoint_list_below_matches_the_app()
    {
        var actual = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => !(endpoint.RoutePattern.RawText ?? "").StartsWith("/api/auth/"))
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Where(method => MutatingMethods.Contains(method))
                .Select(method => $"{method} {Normalize(endpoint.RoutePattern.RawText!)}"))
            .Order()
            .ToList();

        var expected = MutatingEndpoints.Order().ToList();

        // If this fails, add the new endpoint to Endpoints so the matrix covers it.
        Assert.Equal(expected, actual);
    }

    // ---- The matrix ----

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Anonymous_gets_401(string endpoint)
    {
        var response = await SendAsync(endpoint, await ArrangeAsync(), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Authenticated_without_the_write_scope_gets_403(string endpoint)
    {
        // Alice owns everything here, so only the missing scope can cause the 403.
        var response = await SendAsync(endpoint, await ArrangeAsync(), TestTokens.Internal(Alice, scope: null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(OwnedEndpoints))]
    public async Task Authenticated_with_the_scope_but_not_the_owner_gets_403(string endpoint)
    {
        var response = await SendAsync(endpoint, await ArrangeAsync(), TestTokens.Internal(Bob));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Owner_with_the_write_scope_succeeds(string endpoint)
    {
        var response = await SendAsync(endpoint, await ArrangeAsync(), TestTokens.Internal(Alice));

        Assert.True(response.IsSuccessStatusCode,
            $"{endpoint} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Expired_token_is_rejected_on_every_mutating_endpoint(string endpoint)
    {
        var expired = TestTokens.Internal(Alice, expires: DateTime.UtcNow.AddMinutes(-10));

        var response = await SendAsync(endpoint, await ArrangeAsync(), expired);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Collection_owner_comes_from_the_token_not_the_body()
    {
        var response = await SendAsync("POST /api/collections", await ArrangeAsync(), TestTokens.Internal(Alice),
            body: new { name = "Mine", ownerId = Bob });

        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(Alice, created.GetProperty("ownerId").GetString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();

        // Close pooled connections so SQLite releases the file and its side files.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_dbPath + suffix);
    }

    // Alice's quote, and Alice's collection that already holds it.
    private sealed record Arranged(int QuoteId, int CollectionId);

    private async Task<Arranged> ArrangeAsync()
    {
        var alice = TestTokens.Internal(Alice);

        var quote = await PostAsync("/api/quotes", alice, new { author = "Ada", text = "Hello" });
        var collection = await PostAsync("/api/collections", alice, new { name = "Favourites" });
        await PostAsync($"/api/collections/{collection}/items", alice, new { quoteId = quote });

        return new Arranged(quote, collection);
    }

    private async Task<int> PostAsync(string url, string token, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    // Each test arranges fresh data, so the request targets resources that exist.
    private async Task<HttpResponseMessage> SendAsync(string endpoint, Arranged data, string? token, object? body = null)
    {
        var (method, url, defaultBody) = endpoint switch
        {
            "POST /api/quotes" => (HttpMethod.Post, "/api/quotes", (object?)new { author = "Ada", text = "New" }),
            "DELETE /api/quotes/{id}" => (HttpMethod.Delete, $"/api/quotes/{data.QuoteId}", null),
            "POST /api/collections" => (HttpMethod.Post, "/api/collections", new { name = "New collection" }),
            "POST /api/collections/{id}/items" => (HttpMethod.Post, $"/api/collections/{data.CollectionId}/items",
                new { quoteId = await NewQuoteAsync() }),
            "DELETE /api/collections/{id}/items/{quoteId}" => (HttpMethod.Delete,
                $"/api/collections/{data.CollectionId}/items/{data.QuoteId}", null),
            "DELETE /api/collections/{id}" => (HttpMethod.Delete, $"/api/collections/{data.CollectionId}", null),
            _ => throw new ArgumentException($"Unknown endpoint {endpoint}")
        };

        var request = new HttpRequestMessage(method, url);
        if ((body ?? defaultBody) is { } content)
            request.Content = JsonContent.Create(content);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await _client.SendAsync(request);
    }

    // Adding the quote that's already in the collection would be a 400 (duplicate), so
    // the add-item request uses a second quote that exists but isn't in the collection.
    private Task<int> NewQuoteAsync() =>
        PostAsync("/api/quotes", TestTokens.Internal(Alice), new { author = "Ada", text = "Another" });

    // "/api/quotes/{id:int}" → "/api/quotes/{id}", and drop a trailing "/".
    private static string Normalize(string pattern) =>
        System.Text.RegularExpressions.Regex.Replace(pattern, @"\{(\w+):[^}]+\}", "{$1}").TrimEnd('/') switch
        {
            "" => "/",
            var trimmed => trimmed
        };
}
