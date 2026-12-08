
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
- Soft-delete a quote
- Rich `Quote` entity that cannot be created invalid
- Request validation using ValidationProblemDetails
- Centralized exception handling using ProblemDetails
- Dependency injection with singleton, scoped and transient services
- `IClock` abstraction so time can be fixed in tests
- Structured logging
- Cancellation that flows from the request through every layer to EF Core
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

This runs both test projects: `QuotesApi.Tests` (clock and cancellation) and
`QuotesApi.Tests.Domain` (aggregate invariants).

## Dependency injection

Every service declares what it needs in its constructor (or, for minimal API
endpoints, as a handler parameter), and the container supplies it. All
registrations are in `Extensions/ServiceCollectionExtensions.cs`.

| Lifetime | Service | Why this lifetime |
|---|---|---|
| Singleton | `IClock` → `SystemClock` | Stateless and thread-safe, so one instance can be shared for the app's life. |
| Scoped | `QuotesDbContext`, `IQuoteRepository`, `ICollectionRepository` | `DbContext` is not thread-safe and tracks entities, so each HTTP request gets its own. Repositories use that same request's context. |
| Scoped | `ICollectionService` → `CollectionService` | Uses the scoped repositories, so it lives for one request too. |
| Transient | `IQuoteRequestValidator` → `QuoteRequestValidator` | A small stateless helper; a new instance each time means no state can leak between uses. |

A service may only depend on services that live as long as it does or longer.
`QuoteRepository` (scoped) depending on `IClock` (singleton) is safe. The
reverse, a singleton holding a scoped `DbContext`, would share one context
across all requests and corrupt state.

### IClock

No code calls `DateTime.UtcNow` directly. It asks `IClock` instead:

- `Quote.Create(author, text, clock)` stamps `CreatedAt` from the clock it is given.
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
| DELETE | /api/quotes/{id} | Soft-delete quote |
| POST | /api/collections | Create a collection |
| GET | /api/collections/{id} | Get collection by ID |
| POST | /api/collections/{id}/items | Add a quote to a collection |
| DELETE | /api/collections/{id}/items/{quoteId} | Remove a quote from a collection |
| DELETE | /api/collections/{id} | Delete a collection |

## Quote entity

`Quote` is a rich entity: it protects its own rules instead of relying on
whoever creates it.

- **Construction** goes through `Quote.Create(author, text, clock)`, which trims
  the input and returns a `Result<Quote>`: either the quote or a domain error.
  There is no public constructor and no public setter.
- **Author** is 1–200 characters and **Text** is 1–1000 characters, after trimming.
- **Text never changes** after creation; no method can change it.
- **Delete is a soft delete**: `Delete()` sets `IsDeleted`. The row stays, so
  collections that hold the quote keep a valid reference. A global EF query
  filter hides deleted quotes from every query, so `GET` returns 404 for them and
  they cannot be added to collections.

`POST /api/quotes` checks the request shape (`[Required]`) with
`IQuoteRequestValidator`, then calls `Quote.Create`. A rule violation returns
`400` ProblemDetails:

```http
HTTP/1.1 400 Bad Request

{"title":"Invalid quote.","status":400,"detail":"Author must be between 1 and 200 characters."}
```

See [WHY.md](WHY.md) for why the entity was moved from an anemic to a rich model.

## Collection aggregate

A `Collection` is a named, curated set of quotes owned by a user. It is the
aggregate root, and `CollectionItem` (`QuoteId`, `AddedAt`) is an immutable
value object stored as an EF Core owned type in the `CollectionItems` table.

The aggregate enforces these invariants:

- Name is 3–80 characters after trimming, and not empty.
- A collection holds at most 50 quotes.
- A quote can appear only once in a collection.

Endpoints never change items directly. They call `ICollectionService`, which
loads the collection, calls `AddItem`, `RemoveItem` or the constructor, and saves
it through `ICollectionRepository`. A broken invariant throws `DomainException`, which the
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

## Cancellation

When a client disconnects, ASP.NET Core cancels `HttpContext.RequestAborted`.
Each collection endpoint receives that token as a `CancellationToken` parameter
and passes it all the way down:

```text
client disconnects
  → HttpContext.RequestAborted
    → endpoint (CancellationToken parameter)
      → CollectionService
        → ICollectionRepository
          → EF Core (FirstOrDefaultAsync, SaveChangesAsync)
```

- Every async method that does I/O takes a `CancellationToken` as its last
  parameter and passes it to every call it awaits.
- `CollectionService.AddItemAsync` and `RemoveItemAsync` call
  `ThrowIfCancellationRequested()` just before saving, so a change is never
  committed for a client that has already gone.
- `ExceptionHandlingMiddleware` sets status `499 Client Closed Request` when the
  client aborted. The client never sees it; it keeps logs and metrics from
  counting a cancelled request as a success or a server error.
- Startup migrations use `app.Lifetime.ApplicationStopping`.
- The code has no `.Result`, `.Wait()` or `Task.Run`. Methods with no async work
  of their own (`GetAsync`, `DeleteAsync` in the service) return the repository's
  `Task` directly instead of using `async`/`await`.

`QuotesApi.Tests/CancellationTests.cs` proves this:

- `Cancelling_mid_request_stops_the_add_item_operation` starts the API in memory
  with a slow fake repository (`Task.Delay(30s, token)`), sends
  `POST /api/collections/1/items`, and cancels the client while the request is
  running. It asserts that the repository's delay was cancelled and that nothing
  was saved.
- `Middleware_returns_499_when_the_client_aborts` asserts the middleware sets
  status 499 for an aborted request.

## Domain tests

`QuotesApi.Tests.Domain/CollectionInvariantTests.cs` tests every invariant the
`Collection` aggregate enforces, and `QuoteTests.cs` does the same for `Quote`
(length limits and their boundaries, trimming, the clock time, soft delete). The aggregate is plain C#, so the tests run in
memory: no DbContext, no fixtures, no setup methods. Each test arranges a
collection, acts once, and asserts the exception or the resulting state.

| Rule | Tests |
|---|---|
| Name is 3–80 characters after trimming | empty, whitespace only, under 3, over 80 throw; exactly 80 is allowed; name is trimmed |
| Owner is required | missing owner throws |
| At most 50 quotes | the 51st item throws; exactly 50 is allowed |
| A quote appears only once | a duplicate quote ID throws |
| Only existing items can be removed | removing a missing item throws; adding then removing leaves zero items |

Run only the domain tests from the `task9` folder:

```bash
dotnet test QuotesApi.Tests.Domain --logger "console;verbosity=normal"
```

The 12 Collection tests pass. Their test bodies take about 35 ms in total, about 25 ms of which
is one-time warm-up (JIT and FluentAssertions start-up) in the first test; every
other test takes 3 ms or less. The `Duration` in the summary line (about 58 ms)
also includes xUnit's own start-up.

FluentAssertions is pinned to 7.2.0, the last version under the Apache 2.0
license; version 8 and later need a paid license for commercial use.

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
├── Services/          IClock, SystemClock, quote request validator, CollectionService
├── Program.cs
└── QuotesApi.csproj
QuotesApi.Tests/
├── FakeClock.cs
├── CollectionTests.cs
└── CancellationTests.cs
QuotesApi.Tests.Domain/
├── CollectionInvariantTests.cs
└── QuoteTests.cs
```
