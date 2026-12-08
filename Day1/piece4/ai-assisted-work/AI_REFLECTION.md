# AI Reflection: Refactoring OrderService with the Strategy Pattern

## The task

`OrderService.CreateAsync` mixed validation, stock checks and persistence with
six pricing rules: bulk discount, coupons, a priority-customer discount,
shipping, tax and the review status. I used an AI coding assistant (Claude
Code) to move the pricing rules into Strategy classes without changing behavior,
API contracts or database models, and without breaking existing tests.

## How I worked with the AI

I asked for a design first and told the AI not to change any files until I
approved it. The prompt also listed the constraints: use dependency injection,
allow new rules without editing `OrderService`, keep persistence in the
service, and avoid over-engineering.

Before proposing anything, the AI read the code and ran the existing tests
(7 passing). Its proposal was:

- One `IPricingRule` interface with a `PricingStage` (LineDiscount,
  OrderDiscount, Shipping, Tax, Status), so rules always run in the right
  order. A new discount can't accidentally run after tax.
- A `PricingContext` that holds the request, the order and its messages.
- Six small rule classes with named constants instead of magic numbers.
- An optional constructor parameter, so existing tests that call
  `new OrderService(repository)` still compile.

It also explained what it chose not to do, such as using five separate
interfaces or splitting express and standard shipping into separate classes.
It said these would add types without adding value.

## What the AI did well

- **It found details I had left out.** My prompt said "Priority customer
  discount: $5", but the code only applies it when the subtotal is at least
  100. The AI also pointed out that state codes and `"express"` are matched
  case-sensitively, that the bulk discount is checked per line rather than per
  product, and that the coupon minimum uses an unusual rule. A refactor based
  on my description alone would have changed this behavior.
- **It wrote tests before refactoring.** It added 26 characterization tests
  covering boundaries such as quantity 9 vs 10, subtotal 99.99 vs 100, and
  total 999.999 vs 1000.0095. It ran them against the original code first, then
  refactored. All 33 tests passed both before and after.
- **It kept the change small.** It made no unrelated changes and touched only
  `OrderService` and one line in `Program.cs`.

## Limitations and corrections

- **It reported its own limits.** The AI said the tests cannot show whether the
  running app uses the rules registered through DI or the built-in default list,
  because both give the same results.
- **It couldn't push.** The AI committed the work but could not push it,
  because its terminal had no GitHub credentials, so I pushed it myself.
- **The push went to a branch.** The commit went to a new branch
  (`day1/ai-assisted-work`), so piece 4 did not appear in `main` on GitHub.
  I needed to understand branches versus `main` and open a pull request or push
  to `main`.
- **It still needed review.** The AI's output was convincing, but I still had
  to check the design myself. For example, rules change a shared `Order`
  object, and the service falls back to a default rule list, which ties it to
  `PricingRules`.

## How I verified the result

- I reviewed and approved the design before any code was written.
- I confirmed the new tests passed against the original code, not only against
  the refactored code.
- I ran the full suite after the refactor: 33 passing, with a clean build.
- I checked that API contracts, models, the repository and the controller were
  unchanged.

## What I learned

1. **Design first is worth it.** Asking for a plan before any code let me catch
   problems early and keep control of the architecture.
2. **My requirements were incomplete.** The code was the real specification.
   The AI was most useful when it checked my description against the code.
3. **Characterization tests make refactoring safe.** Tests that pass before
   and after a change are much stronger evidence than tests written afterwards.
4. **I am still responsible for the result.** The AI speeds up the work, but I
   still need to read the diff, run the tests, and understand git (commits,
   branches, remotes) to finish the job.


