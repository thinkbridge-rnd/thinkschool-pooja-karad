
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

## Project Structure

```text
QuotesApi/
├── Data/
├── Extensions/
├── Middleware/
├── Migrations/
├── Models/
├── Repositories/
├── Program.cs
└── QuotesApi.csproj
```
