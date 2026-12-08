# Prompt: Generate a Deliberately Bad ASP.NET Core OrderController

Act as a senior .NET developer creating a legacy-code refactoring exercise.

Generate a deliberately poorly designed `OrderController.cs` for an ASP.NET Core 10 Web API using Entity Framework Core.

Requirements:

1. Write approximately 300 lines of C# code.
2. Implement one giant `POST /api/orders` action.
3. Put all responsibilities inside the controller:
   - HTTP request handling
   - Business logic
   - Database access using EF Core
   - Input validation
   - Order calculations
   - Inventory checks
   - HTTP response construction
4. Include exactly four empty `catch { }` blocks that silently swallow exceptions.
5. Use synchronous EF Core database operations such as `FirstOrDefault()`, `SaveChanges()` and `ToList()` inside an async action.
6. Return `object` instead of strongly typed response models or ActionResult types.
7. Include no automated tests.
8. Introduce at least two subtle bugs:
   - One off-by-one error.
   - One potential null reference exception.
9. Use poor separation of concerns and duplicate code.
10. Include magic numbers and hardcoded business rules.
11. Mix database entities, business calculations and HTTP response objects.
12. Use inconsistent naming and unnecessary nested conditional statements.
13. Include poor exception handling and insufficient input validation.

Technical requirements:

- Use C# and ASP.NET Core 10.
- Use Entity Framework Core.
- Create realistic Order, OrderItem and Product entities.
- Include an OrderDbContext.
- Make the controller and supporting types internally consistent.
- Include necessary namespaces and dependencies.
- The code should be realistic legacy code rather than intentionally nonsensical code.
- Do not refactor or improve anything.
- Do not explain the code.
- Output the complete source code only.

Save the result as `OrderController.cs` without changing its contents.