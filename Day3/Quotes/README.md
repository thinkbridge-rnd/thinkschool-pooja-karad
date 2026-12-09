
# Quotes API

An ASP.NET Core 10 Minimal API built using Entity Framework Core and SQLite.

## Technology Stack

- C#
- .NET 10
- ASP.NET Core Minimal API
- Entity Framework Core 10
- SQLite (local development, unit tests)
- SQL Server 2022 (integration tests, via Testcontainers)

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
- JWT login with your own issuer; writes to `/api/quotes` need a bearer token
- Microsoft Entra ID access tokens accepted alongside internal JWTs
- Authorization policies: a claim-based scope check and a custom "delete your own quote" rule

## Run Locally

Navigate to the project directory:

```bash
cd QuotesApi
```

Restore dependencies:

```bash
dotnet restore
```

Set the secrets once (stored outside the repo by `dotnet user-secrets`; the app
will not start without a signing key):

```bash
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "DemoUser:Password" "<choose a password>"
```

Start the API:

```bash
dotnet run --urls http://localhost:5000
```

The SQLite database is created automatically.

## Run tests

From the `Day3/Quotes` folder:

```bash
dotnet test QuotesApi/QuotesApi.sln
```

This runs all four test projects:

| Project | Kind | What it covers |
|---|---|---|
| `Quotes.Tests.Unit` | Unit (xUnit, FluentAssertions, NSubstitute) | One test class per production class: `QuoteRequestValidator`, `Quote`, `RefreshToken`, `AuthService`, `CollectionService` |
| `QuotesApi.Tests.Domain` | Unit | Entity and aggregate invariants |
| `Quotes.Tests.Integration` | Integration (`WebApplicationFactory`, real SQL Server via Testcontainers, fake clock) | Every endpoint, success and failure paths, auth, ProblemDetails, SQL Server migrations, datetime precision |
| `QuotesApi.Tests` | Integration (`WebApplicationFactory`) | Auth, authorization, refresh tokens, cancellation |

Unit tests are named `Method_StateUnderTest_ExpectedBehavior` and follow
Arrange–Act–Assert with no shared setup: each test creates its own system under
test, `FakeClock` and fakes. `[Theory]` + `[InlineData]` cover parameterized cases.
`AuthService` uses `QuotesDbContext` directly, so its tests use an in-memory SQLite
database (`InMemoryQuotesDb`) instead of a mock; `CollectionService` depends only on
interfaces, so its repositories are NSubstitute fakes.

```bash
dotnet test Quotes.Tests.Unit --logger "console;verbosity=normal"
```

**Integration tests (real SQL Server).** In-memory SQLite misses SQL Server
behaviour (collation, transaction isolation, datetime precision), so these tests
run against a real SQL Server 2022 started with Testcontainers.

- `SqlServerFixture` (an xUnit collection fixture) starts one
  `mcr.microsoft.com/mssql/server:2022-latest` container before the first test
  and removes it after the last. Its connection string comes from the container.
- `QuotesApiFactory : WebApplicationFactory<Program>` boots the real app and sets
  `Database:Provider=SqlServer` plus that connection string, pointed at a database
  name no other test uses. `Program.cs` runs `MigrateAsync()`, which creates the
  database and applies the SQL Server migrations. `IClock` is replaced by a
  `FakeClock`.
- Every test creates its own factory and `HttpClient` and seeds its own data
  (log in, create quotes), so each test gets a fresh database and nothing is shared.

**Docker must be running** for these tests. The first run downloads the SQL Server
image (about 1.5 GB); later runs reuse it. The other three test projects do not
need Docker.

```bash
dotnet test Quotes.Tests.Integration --logger "console;verbosity=normal"
```

**Two databases, two sets of migrations.** The app uses SQLite by default.
`Database:Provider=SqlServer` switches it to `SqlServerQuotesDbContext`, a subclass
with the same model and its own migrations in `Migrations/SqlServer` (SQLite
migrations use SQLite column types and cannot run on SQL Server). After a model
change, add a migration for both, from the `QuotesApi` folder:

```bash
dotnet ef migrations add <Name> --context QuotesDbContext
dotnet ef migrations add <Name> --context SqlServerQuotesDbContext --output-dir Migrations/SqlServer -- --Database:Provider SqlServer
```

**CI:** `.github/workflows/day3-quotes-tests.yml` (at the repository root) runs
the same build and tests on every push and pull request that changes
`Day3/Quotes`, and uploads the test results as an artifact. GitHub-hosted runners
already have Docker, so Testcontainers works there with no setup; a separate step
pulls the SQL Server image first.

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
| POST | /api/auth/login | Log in; returns tokens |
| POST | /api/auth/refresh | Exchange a refresh token for a new pair |
| POST | /api/auth/logout | Revoke a refresh token |
| GET | /api/quotes?page=1&size=10 | Get paginated quotes |
| POST | /api/quotes | Create a quote (token required) |
| GET | /api/quotes/{id} | Get quote by ID |
| DELETE | /api/quotes/{id} | Soft-delete quote (token required) |
| POST | /api/collections | Create a collection |
| GET | /api/collections/{id} | Get collection by ID |
| POST | /api/collections/{id}/items | Add a quote to a collection |
| DELETE | /api/collections/{id}/items/{quoteId} | Remove a quote from a collection |
| DELETE | /api/collections/{id} | Delete a collection |

## Authentication

The API issues and validates its own JWTs.

```text
POST /api/auth/login {"email", "password"}
  → find the user by email → BCrypt.Verify(password, PasswordHash)
  → {"access_token", "refresh_token", "expires_in"}

POST/DELETE /api/quotes with  Authorization: Bearer <access_token>
  → UseAuthentication checks signature, issuer, audience and expiry
  → UseAuthorization enforces RequireAuthorization(), or returns 401
```

Every mutating endpoint requires a token and a policy (see Authorization below);
the `GET` endpoints and `/api/auth/*` stay open.

**Settings** (`JwtOptions`, bound from the `Jwt` section with `IOptions` and
validated at startup):

| Setting | Where | Default |
|---|---|---|
| `Jwt:Issuer`, `Jwt:Audience` | `appsettings.json` | `QuotesApi` |
| `Jwt:AccessTokenMinutes` | `appsettings.json` | 15 |
| `Jwt:RefreshTokenDays` | `appsettings.json` | 7 |
| `Jwt:SigningKey` | user-secrets locally; environment variable or secret store elsewhere | none: startup fails without a key of at least 32 bytes |

In Development a demo user is created at startup from `DemoUser:Email`
(`demo@quotes.local`) and `DemoUser:Password` (user-secrets). There is no
register endpoint.

**Security choices**

- Passwords are hashed with BCrypt (`BCrypt.Net-Next`); only the hash is stored.
- Tokens are signed with HS256 and a key of at least 256 bits from configuration.
- Validation checks issuer, audience, signing key, algorithm (HS256 only) and
  lifetime, with a 30-second `ClockSkew` instead of the 5-minute default.
- An unknown email and a wrong password return the same `401`, and both run a
  BCrypt check, so neither the message nor the response time reveals which
  emails exist.
- The refresh token is 64 random bytes; only its SHA-256 hash is stored in
  `RefreshTokens`. It is single-use and rotated on every refresh (see below).

**Try it** (app running on port 5000):

```bash
# 1. No token → 401
curl -i -X POST http://localhost:5000/api/quotes \
  -H "Content-Type: application/json" -d '{"author":"Ada","text":"Hi"}'

# Log in and keep the access token
TOKEN=$(curl -s -X POST http://localhost:5000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"demo@quotes.local","password":"<your password>"}' \
  | python3 -c "import sys, json; print(json.load(sys.stdin)['access_token'])")

# 2. Valid token → 201 Created
curl -i -X POST http://localhost:5000/api/quotes \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" -d '{"author":"Ada","text":"Hi"}'
```

For an expired token, start the app with a one-minute lifetime
(`Jwt__AccessTokenMinutes=1 dotnet run --urls http://localhost:5000`), log in,
wait about 90 seconds, and repeat request 2. The response is `401` with:

```http
WWW-Authenticate: Bearer error="invalid_token", error_description="The token expired at '...'"
```

`QuotesApi.Tests/AuthTests.cs` covers the same cases automatically; the expired
token is minted with a `FakeClock` set one hour in the past.

## Entra ID

The API also trusts access tokens issued by Microsoft Entra ID, for SPA users.
Internal callers keep using `/api/auth/login`. Three schemes in
`Extensions/AuthServiceCollectionExtensions.cs` make this work:

| Scheme | Accepts |
|---|---|
| `Bearer` | Internal JWTs: HS256, issuer `QuotesApi`, signed with `Jwt:SigningKey` (unchanged) |
| `Entra` | Entra v2 access tokens: `Authority = https://login.microsoftonline.com/{tenant}/v2.0`; signing keys come from Entra's OpenID metadata |
| `InternalOrEntra` (default) | A policy scheme. It reads the token's `iss`: this tenant's v2 issuer goes to `Entra`, anything else to `Bearer` |

The selector only reads `iss` to choose a scheme. The chosen scheme still
validates the signature, issuer, audience and lifetime, so a token with a forged
`iss` fails that scheme's checks.

**Settings** (`EntraOptions`, bound from the `AzureAd` section and validated at
startup). These are identifiers, not secrets, so they live in `appsettings.json`:

| Setting | Value |
|---|---|
| `AzureAd:TenantId` | Directory (tenant) ID |
| `AzureAd:ClientId` | Application (client) ID; v2 tokens use it as `aud` |
| `AzureAd:Audience` | Application ID URI, `api://{client-id}`, also accepted as `aud` |

**App registration** (Azure portal → Microsoft Entra ID → App registrations):

1. Register `QuotesApi` as a single-tenant app.
2. In **Expose an API**, set the Application ID URI to `api://{client-id}` and add
   the scope `Quotes.ReadWrite`.
3. Add the Azure CLI (`04b07795-8ddb-461a-bbee-02f9e1bf7b46`) as an authorized
   client application for that scope, so `az` can request tokens.
4. In **Manifest**, set `accessTokenAcceptedVersion` to `2`. Otherwise Entra
   issues v1 tokens with issuer `https://sts.windows.net/{tenant}/`, and the API
   rejects them.

**Try it:**

```bash
az login --tenant <tenant-id>
TOKEN=$(az account get-access-token \
  --scope api://<client-id>/Quotes.ReadWrite --query accessToken -o tsv)

curl -i -X POST http://localhost:5000/api/quotes \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"author":"Seneca","text":"We suffer more in imagination than in reality."}'
```

The response is `201 Created`. Entra puts delegated scopes in one space-separated
`scp` claim, while the policies check `scope`. After the Entra scheme validates a
token, `OnTokenValidated` adds the matching internal scope
(`scp` `Quotes.ReadWrite` → `scope` `quotes.write`), so both kinds of caller pass
the same policies. A token with a changed signature or payload gets `401`.
`QuotesApi.Tests/AuthSchemeSelectionTests.cs` covers the scheme selection.

## Authorization

Authentication answers "who are you?" (`401` when the token is missing or
invalid). Authorization answers "are you allowed?" (`403` when a valid caller
breaks a rule). Endpoints name a **policy**, never a role, so a rule can change
in one place. The policies are defined in `Program.cs`:

| Policy | Kind | Rule | Applied to |
|---|---|---|---|
| `can-edit-quotes` | Claim-based | `RequireClaim("scope", "quotes.write")` | Every mutating endpoint |
| `can-delete-own-quote` | Custom requirement | The caller's `sub` equals the quote's `CreatedBy` | `DELETE /api/quotes/{id}` |
| `can-manage-own-collection` | Custom requirement | The caller's `sub` equals the collection's `OwnerId` | Add item, remove item, delete collection |

- Internal tokens from `/api/auth/login` carry `scope = quotes.write`; Entra
  tokens get it from `scp` `Quotes.ReadWrite` (see Entra ID above).
- A new collection's owner is the caller's `sub`. An `ownerId` in the request
  body is ignored, so nobody can create a collection in someone else's name.
- `QuoteOwnerRequirement` (an `IAuthorizationRequirement`) names the rule, and
  `QuoteOwnerHandler` (an `AuthorizationHandler<QuoteOwnerRequirement>`) checks
  it. The handler is registered as scoped and gets `IQuoteRepository` from DI. It
  reads the quote `id` from the route, loads the quote and compares owners.
- A missing quote passes the handler, so `DELETE` returns `404`, not `403`.
- `Quote.CreatedBy` is set from the creator's `sub` (migration `AddQuoteOwner`).
  Quotes created before this change have no owner, so nobody can delete them.

| Request | Result |
|---|---|
| `POST` without a token | `401` |
| `POST` with a valid token but no `quotes.write` scope | `403` |
| `POST` with `quotes.write` | `201` |
| `DELETE` another user's quote | `403` (quote is kept) |
| `DELETE` your own quote | `204` |
| `DELETE` a quote that doesn't exist | `404` |

`QuotesApi.Tests/AuthorizationPolicyTests.cs` covers each row with tokens signed
by the test key, and `QuotesApi.Tests.Domain/QuoteOwnershipTests.cs` covers
`Quote.IsOwnedBy`.

### End-to-end auth tests

`QuotesApi.Tests/EndpointSecurityTests.cs` runs the same checks against every
mutating endpoint (create/delete quote, create/delete collection, add/remove
item):

| Case | Expected | Test |
|---|---|---|
| Anonymous | `401` | `Anonymous_gets_401` |
| Authenticated, no `quotes.write` scope | `403` | `Authenticated_without_the_write_scope_gets_403` |
| Authenticated with the scope, not the owner | `403` | `Authenticated_with_the_scope_but_not_the_owner_gets_403` |
| Owner with the scope | `2xx` | `Owner_with_the_write_scope_succeeds` |
| Expired token | `401` | `Expired_token_is_rejected_on_every_mutating_endpoint` (and `AuthTests`) |
| Revoked refresh chain | `401` | `RefreshTokenTests.Reusing_a_rotated_token_revokes_the_whole_chain` |

Two guard tests keep this complete. One scans the app's endpoints and fails if any
`POST`, `PUT`, `PATCH` or `DELETE` outside `/api/auth/*` has no named policy. The
other fails if a new mutating endpoint is missing from the test's endpoint list,
so the matrix covers it too. `EntraScopeMappingTests.cs` covers the `scp` →
`scope` mapping.

## Refresh token rotation

Access tokens last 15 minutes; refresh tokens last 7 days, are stored
server-side (as SHA-256 hashes), and work **once**. Every token issued from one
login belongs to the same **family**:

```text
login → R1 ──refresh──▶ R2 ──refresh──▶ R3 (current)
        revoked,           revoked,
        replaced by R2     replaced by R3
```

| Column | Meaning |
|---|---|
| `TokenHash` | SHA-256 of the token; the raw token is never stored |
| `UserId` | Owner |
| `FamilyId` | Same for every token in one login's chain |
| `ExpiresAt` | Issue time + `Jwt:RefreshTokenDays` |
| `RevokedAt` | When it was used, logged out, or revoked with its family |
| `ReplacedByTokenHash` | Hash of the token that replaced it (a hash, not the raw token, so the table never holds a usable token) |

`POST /api/auth/refresh` with `{"refresh_token": "..."}`:

1. Unknown, expired, logged-out or already-revoked token → `401`.
2. **Already replaced → reuse.** A legitimate client only holds the newest token,
   so this copy has leaked. Every token in the family is revoked, so the attacker
   and the user must both log in again, and a security warning is logged (event
   `4001 RefreshTokenReuse`, with user id and family id; never the token).
3. Otherwise a new access + refresh pair is issued in the same family, and the
   old token gets `RevokedAt = now` and `ReplacedByTokenHash = hash(new token)`.

Every failure returns the same `401 "Invalid refresh token."`; the reason is only
in the server log.

**Racing refreshes:** `RevokedAt` is an EF concurrency token. If two requests
refresh the same token at the same moment, only one save succeeds; the other is
treated as reuse and revokes the family.

`POST /api/auth/logout` with `{"refresh_token": "..."}` revokes the token if it is
active and always returns `204`, so it never reveals whether the token existed.
Access tokens already issued stay valid until they expire (at most 15 minutes).

**Try it:**

```bash
LOGIN='{"email":"demo@quotes.local","password":"<your password>"}'
R1=$(curl -s -X POST http://localhost:5000/api/auth/login -H "Content-Type: application/json" -d "$LOGIN" \
  | python3 -c "import sys, json; print(json.load(sys.stdin)['refresh_token'])")

# Rotate: R1 → R2 (200)
R2=$(curl -s -X POST http://localhost:5000/api/auth/refresh -H "Content-Type: application/json" \
  -d "{\"refresh_token\":\"$R1\"}" | python3 -c "import sys, json; print(json.load(sys.stdin)['refresh_token'])")

# Reuse R1 → 401, and the app log shows "Security: refresh token reuse detected"
curl -i -X POST http://localhost:5000/api/auth/refresh -H "Content-Type: application/json" -d "{\"refresh_token\":\"$R1\"}"

# The chain is dead: R2 → 401 as well
curl -i -X POST http://localhost:5000/api/auth/refresh -H "Content-Type: application/json" -d "{\"refresh_token\":\"$R2\"}"
```

`QuotesApi.Tests/RefreshTokenTests.cs` covers rotation, reuse detection (the
whole chain revoked and the security event logged), reuse isolation between
logins, logout, and expired tokens.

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
  -H "Authorization: Bearer $TOKEN" \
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
├── Authorization/     policy names, quote and collection owner requirements and handlers
├── Data/
├── Domain/
├── Extensions/
├── Middleware/
├── Migrations/
├── Models/
├── Repositories/
├── Options/           JwtOptions, EntraOptions
├── Services/          IClock, SystemClock, quote request validator, CollectionService, AuthService
├── Program.cs
└── QuotesApi.csproj
QuotesApi.Tests/
├── FakeClock.cs
├── CollectionTests.cs
├── CancellationTests.cs
├── AuthTests.cs
├── AuthSchemeSelectionTests.cs
├── AuthorizationPolicyTests.cs
├── EndpointSecurityTests.cs
├── EntraScopeMappingTests.cs
├── TestTokens.cs
├── RefreshTokenTests.cs
└── TestSettings.cs
Quotes.Tests.Unit/
├── QuoteRequestValidatorTests.cs
├── QuoteTests.cs
├── RefreshTokenTests.cs
├── AuthServiceTests.cs
├── CollectionServiceTests.cs
├── FakeClock.cs
└── InMemoryQuotesDb.cs
Quotes.Tests.Integration/
├── SqlServerFixture.cs          Testcontainers: one SQL Server 2022 for the whole run
├── QuotesApiFactory.cs          WebApplicationFactory: SQL Server (own database per test) + FakeClock
├── QuoteEndpointsTests.cs
├── CollectionEndpointsTests.cs
├── AuthEndpointsTests.cs
├── MigrationTests.cs
├── SqlServerBehaviourTests.cs   checks only the real engine can fail (datetime precision)
├── Api.cs                       helpers that send real requests (login, create)
└── FakeClock.cs
QuotesApi.Tests.Domain/
├── CollectionInvariantTests.cs
├── QuoteOwnershipTests.cs
└── QuoteTests.cs
```
