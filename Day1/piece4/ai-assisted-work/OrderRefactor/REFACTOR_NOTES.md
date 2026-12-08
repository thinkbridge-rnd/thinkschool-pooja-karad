# Order controller refactoring notes

These observations refer to the unmodified original in
`Controllers/OrderController.txt`. The original is exercise material, not a
production-ready implementation.

| Smell or defect | Consequence | Intended fix |
| --- | --- | --- |
| One action owns HTTP, validation, pricing, inventory and persistence. | Changes are hard to isolate and test. | Move business decisions to a service and EF operations to a repository; keep HTTP mapping in the controller. |
| The processing loop stops at `Count - 1`. | The last item is omitted, and single-item orders contain no items. | Process every requested line and test both single- and multi-item orders. |
| A product is dereferenced before its null check. | An unknown product causes a null-reference exception instead of a useful client error. | Check for a missing product before reading its properties. |
| Four empty catches discard all exceptions. | Database failures can look like successful orders. | Remove catches that cannot recover; log and propagate any specifically handled failures. |
| Synchronous EF operations run inside an async action. | Database I/O blocks request threads and harms scalability. | Use asynchronous EF operations and propagate cancellation. |
| `Task.Delay(1)` makes the action appear asynchronous without doing useful work. | Adds latency without making database access nonblocking. | Remove the delay. |
| Stock updates are saved one line at a time before the order is saved. | Failures can leave inventory reduced without a matching order. | Persist inventory and the order atomically in one transaction. |
| Stock checks and updates are separate and have no concurrency control. | Concurrent orders can oversell inventory. | Enforce stock availability atomically and test concurrent requests against the selected database provider. |
| Duplicate product lines are checked individually. | Each line can pass while their combined quantity exceeds stock. | Aggregate quantities per product before checking and updating inventory. |
| The request validates only a name, items and quantities. | Missing addresses and malformed or unsupported values reach business logic. | Define and enforce explicit request validation rules. |
| Every product is loaded before checking requested IDs, then queried again for each line. | Database work grows with the catalog and line count. | Fetch only requested products in a bounded query. |
| The action returns `object` and anonymous response data. | The API contract is difficult to discover and validate. | Define typed request and response models and explicit HTTP result types. |
| The response exposes EF order-item entities. | Persistence fields and future entity changes can leak into the API. | Map entities to dedicated response DTOs. |
| Tax, shipping, coupons and discount thresholds are magic numbers. | Business rules are difficult to find and easy to change inconsistently. | Give the existing rules named constants or focused policy methods and test their boundaries. |
| Coupon comparisons use culture-dependent `ToUpper()`. | Coupon matching can vary with server culture. | Use an explicit ordinal, case-insensitive comparison. |
| Several `SaveChanges()` calls and a swallowed insert failure precede a success response. | A response can contain an unset order ID or a status not saved to the database. | Save once, let persistence failures propagate, and return success only after persistence succeeds. |
| Prior orders are loaded in full, including the newly inserted order. | Unnecessary data is fetched and the repeat-customer threshold is ambiguous. | Define whether the current order counts, then use a targeted count or existence query. |
| Input line prices and totals are not rounded explicitly. | Monetary results may differ from business expectations or database precision. | Agree on currency precision and rounding rules, then apply and test them consistently. |
| The EF context and provider are not registered in the current application. | The original cannot be built or activated as an endpoint in this project. | Add the appropriate EF Core provider and configure the context through dependency injection. |
| No automated tests cover the original. | Regressions and intentional behavior changes are difficult to distinguish. | Establish a runnable baseline and add focused unit and integration tests before relying on the refactor. |

The off-by-one, null-reference, atomicity and concurrency repairs intentionally
change faulty behavior. Capture existing behavior separately from the tests for
the desired corrected behavior.
