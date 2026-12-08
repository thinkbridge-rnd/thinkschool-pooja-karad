# Order API exercise

The original generated controller remains in `Controllers/OrderController.txt`;
`prompt.md` contains its generation prompt and `REFACTOR_NOTES.md` records the
review. The corrected API uses a controller, service and EF Core repository.

## Run

Install the .NET 10 SDK, then run `dotnet run --project OrderRefactor.csproj`.
The app creates `orders.db` in the working directory on first startup. Configure
the SQLite connection with `ConnectionStrings:Orders` in configuration or the
`ConnectionStrings__Orders` environment variable. `EnsureCreated` is intended
for this exercise; use EF migrations for schema changes in a deployed system.

There is no product-management endpoint or seed data. Add products to the
`Products` table before using the example request in `OrderRefactor.http`.
`POST /api/orders` returns a typed order on success, 400 for invalid input, or
409 if stock is insufficient or changes during reservation. Unexpected database
errors are not suppressed. Inventory changes and order creation share a
transaction; conditional stock updates prevent overselling.

The existing pricing thresholds and tax/shipping rules are retained, except
that every line is now processed. Duplicate lines count together for stock.
Repeat customers have at least five prior orders with the same nonempty email.
Prices are not rounded beyond the supplied business rules.

Pricing rules (bulk discount, coupons, priority discount, shipping, tax and
review status) are separate `IPricingRule` classes in `Services/Pricing/`. Each
rule declares a `PricingStage`, and rules run in stage order. To add a rule,
implement `IPricingRule` and add it to `PricingRules.Default`; `OrderService`
needs no change.

## Test

Run `dotnet test OrderRefactor.Tests/OrderRefactor.Tests.csproj`. Tests use an
isolated in-memory SQLite database and do not modify `orders.db`.
The included GitHub Actions workflow runs the same test command when this
directory is used as the repository root.
