
# Quotes API

An ASP.NET Core 10 Minimal API built using Entity Framework Core and SQLite.

## Technology Stack

- C#
- .NET 10
- ASP.NET Core Minimal API
- Entity Framework Core 10
- SQLite

## Features

- Retrieve quotes with pagination
- Create a quote
- Retrieve a quote by ID
- Delete a quote
- Request validation using ValidationProblemDetails
- Centralized exception handling using ProblemDetails
- Dependency injection with singleton, scoped and transient services
- `IClock` abstraction so time can be fixed in tests
- Structured logging
- Cancellation token support
- Automatic database migrations at startup

## Run Locally

Navigate to the project directory:

```bash
cd QuotesApi
```

Restore dependencies:

```bash
dotnet restore
```

Start the API:

```bash
dotnet run --urls http://localhost:5000
```

The SQLite database is created automatically.

## Run tests

From the `task8` folder:

```bash
dotnet test QuotesApi/QuotesApi.sln
```

## Dependency injection

Every service declares what it needs in its constructor (or, for minimal API
endpoints, as a handler parameter), and the container supplies it. All
registrations are in `Extensions/ServiceCollectionExtensions.cs`.

| Lifetime | Service | Why this lifetime |
|---|---|---|
| Singleton | `IClock` → `SystemClock` | Stateless and thread-safe, so one instance can be shared for the app's life. |
| Scoped | `QuotesDbContext`, `IQuoteRepository`, `ICollectionRepository` | `DbContext` is not thread-safe and tracks entities, so each HTTP request gets its own. Repositories use that same request's context. |
| Transient | `IQuoteRequestValidator` → `QuoteRequestValidator` | A small stateless helper; a new instance each time means no state can leak between uses. |

A service may only depend on services that live as long as it does or longer.
`QuoteRepository` (scoped) depending on `IClock` (singleton) is safe. The
reverse, a singleton holding a scoped `DbContext`, would share one context
across all requests and corrupt state.

### IClock

No code calls `DateTime.UtcNow` directly. It asks `IClock` instead:

- `QuoteRepository` gets `IClock` through its constructor and sets `Quote.CreatedAt`.
- `Collection.AddItem(quoteId, clock)` takes the clock as a parameter, because
  EF Core (not the DI container) creates the `Collection` entity.

In production the clock is `SystemClock`. Tests use `FakeClock`
(`QuotesApi.Tests/FakeClock.cs`), which returns a fixed time and only moves when
the test calls `Advance`, so tests can assert exact timestamps.

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| GET | /api/quotes?page=1&size=10 | Get paginated quotes |
| POST | /api/quotes | Create a quote |
| GET | /api/quotes/{id} | Get quote by ID |
| DELETE | /api/quotes/{id} | Delete quote |
| POST | /api/collections | Create a collection |
| GET | /api/collections/{id} | Get collection by ID |
| POST | /api/collections/{id}/items | Add a quote to a collection |
| DELETE | /api/collections/{id}/items/{quoteId} | Remove a quote from a collection |
| DELETE | /api/collections/{id} | Delete a collection |

## Collection aggregate

A `Collection` is a named, curated set of quotes owned by a user. It is the
aggregate root, and `CollectionItem` (`QuoteId`, `AddedAt`) is an immutable
value object stored as an EF Core owned type in the `CollectionItems` table.

The aggregate enforces these invariants:

- Name is 3–80 characters after trimming, and not empty.
- A collection holds at most 50 quotes.
- A quote can appear only once in a collection.

Endpoints never change items directly. They load the collection, call
`AddItem`, `RemoveItem` or the constructor, and save it through
`ICollectionRepository`. A broken invariant throws `DomainException`, which the
exception middleware returns as `400` ProblemDetails:

```bash
curl -i -X POST http://localhost:5000/api/collections/1/items \
  -H "Content-Type: application/json" -d '{"quoteId":1}'
```

```http
HTTP/1.1 400 Bad Request
Content-Type: application/problem+json

{"title":"Business rule violated.","status":400,"detail":"Quote 1 is already in this collection.","instance":"/api/collections/1/items"}
```

## Project Structure

```text
QuotesApi/
├── Data/
├── Domain/
├── Extensions/
├── Middleware/
├── Migrations/
├── Models/
├── Repositories/
├── Services/          IClock, SystemClock, quote request validator
├── Program.cs
└── QuotesApi.csproj
QuotesApi.Tests/
├── FakeClock.cs
└── CollectionTests.cs
```
