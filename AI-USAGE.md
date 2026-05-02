# AI Usage Documentation

## AI Strategy

### Tools Used
- **GitHub Copilot** (Claude) — Primary AI assistant for architecture planning, code generation, and test creation within VS Code.

### Context Management
- Provided the full assignment requirements as context to establish architectural constraints upfront.
- Used iterative prompting: first discussed architecture and tech stack decisions, then proceeded to implementation.
- Maintained clean separation between planning (what to build) and execution (building it).
- Provided feedback on each generated component before moving to the next.

### Architecture Alignment
- Explicitly specified .NET 8, MongoDB, Redis, and RabbitMQ as the required stack.
- Requested clean layering: Controllers → Services → Repositories with proper interface abstractions.
- Ensured all infrastructure connections are configurable via environment variables/appsettings.

## Human Audit

### Accepted Suggestions
1. **Atomic stock reservation with `FindOneAndUpdate`** — AI suggested using MongoDB's atomic operations with a conditional filter for race-condition-safe stock management. Accepted because it avoids the complexity of distributed locks while providing correctness.
2. **Topic exchange for RabbitMQ** — Accepted the topic exchange pattern over direct exchange for flexibility in routing future event types.
3. **Cache invalidation on order creation** — AI suggested invalidating the product list cache after stock changes. Accepted as it maintains consistency between cache and database.
4. **Stock rollback in catch block** — AI suggested rolling back all reserved stock if any item fails during order creation. Accepted for transactional consistency.

### Rejected/Modified Suggestions
1. **Singleton lifetime for services** — Initially suggested singleton for all services. Modified to use Scoped for business services (OrderService, ProductService) to align with proper request lifecycle, while keeping repositories and infrastructure as singletons.
2. **Generic repository pattern** — Rejected over-abstraction of a generic `IRepository<T>`. Kept purpose-specific repository interfaces that expose domain-meaningful operations.
3. **Full CQRS pattern** — Rejected as over-engineering for this scope. Simple service layer is sufficient for the current requirements.

## Verification

### Test Generation
- AI generated unit tests covering:
  - Order creation with valid data (happy path)
  - Validation failures (empty items, missing email)
  - Insufficient stock scenarios
  - Non-existent product handling
  - Stock rollback on partial failure
  - Status transition matrix (valid and invalid)
  - Cache hit/miss behavior for products

### Correctness Validation
- Reviewed all status transition combinations manually against the state machine diagram.
- Verified that the `IsValidTransition` method matches the assignment's lifecycle requirements.
- Confirmed that mocks properly isolate unit tests from infrastructure dependencies.
- Validated that the stock reservation logic uses atomic MongoDB operations (not read-then-write).
- Ensured all test assertions match expected business behavior documented in the assignment.

### Test Count
- **10+ unit tests** across 3 test files covering:
  - `OrderServiceTests` (6 tests) — creation, validation, stock reservation, rollback
  - `StatusTransitionTests` (16 theory cases + 1 fact) — full transition matrix
  - `ProductServiceTests` (3 tests) — caching behavior
