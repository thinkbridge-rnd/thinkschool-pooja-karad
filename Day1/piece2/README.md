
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
- Dependency injection with a scoped repository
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
├── Program.cs
└── QuotesApi.csproj
```
