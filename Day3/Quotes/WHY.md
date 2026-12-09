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
