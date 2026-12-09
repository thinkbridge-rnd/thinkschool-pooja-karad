# Why a rich Quote

The anemic `Quote` was a bag of public setters. Its rules lived in
`CreateQuoteRequest` attributes, so they only held for data that came through
`POST /api/quotes`. Any other code could write `new Quote { Text = "" }` and save
it.

The rich model moves the rules into the entity:

- **One place for the rules.** `Quote.Create` is the only way to make a quote, so
  every path (endpoint, seed script, import job, test) gets the same 1–1000 and
  1–200 checks. The limits had already drifted: the request allowed a 100-character
  author while the task needs 200. Now there is one constant.
- **Text is immutable.** With no setter, a quote saved in someone's collection
  can't quietly change meaning.
- **Soft delete.** The old `DELETE` removed the row, leaving `CollectionItem.QuoteId`
  pointing at nothing. Now the row stays and a query filter hides it.

**The bug the anemic version would ship:** a CSV import that does
`new Quote { Author = row[0], Text = row[1] }`. It skips the request validator,
and SQLite does not enforce `HasMaxLength`, so empty and 3,000-character quotes
are saved. Nothing fails until a client displays them. With the rich model that
code doesn't compile; the import must call `Quote.Create`, which returns an
error for each bad row.

# Why the integration tests use a real SQL Server

The integration tests used in-memory SQLite, which is fast but is not the engine
production would run. SQLite stores dates as text, ignores `HasMaxLength`, compares
text case-sensitively by default and has much simpler locking. A test can pass on
SQLite and the same code can still fail on SQL Server.

The tests now start a real SQL Server 2022 with Testcontainers, so they run against
the engine's own column types, collation and transactions.

- **One container, one database per test.** Starting SQL Server takes ~15 s, so all
  tests share one container. Each test gets its own new database on it, so tests
  stay isolated.
- **Separate SQL Server migrations.** The SQLite migrations contain SQLite types
  (`TEXT`, `Sqlite:Autoincrement`) and fail on SQL Server, so `SqlServerQuotesDbContext`
  has its own migrations in `Migrations/SqlServer`. The startup migration path is the
  same one production would use.
- **The trade-off:** the integration tests need Docker and take ~25 s instead of ~5 s.
  Unit tests still use SQLite and need nothing.

**The bug it catches:** `CreatedAt` saved into an old `datetime` column (for example a
hand-written migration, or a column made with `HasColumnType("datetime")`) is rounded
to ~3 ms on SQL Server. Code that compares timestamps, such as refresh-token expiry or
"did this change since I read it", then behaves differently in production. SQLite
keeps the full value, so it would never show this.
`SqlServerBehaviourTests` saves a time with 100-nanosecond detail and checks that it
comes back unchanged.
