# ATLAS Architecture

ATLAS is a Windows desktop application organised as Clean Architecture. Dependencies point inwards.

```mermaid
flowchart LR
    Desktop["ATLAS.Desktop\nWinForms + DevExpress\n(views, dialogs, theme)"] --> Application
    Desktop --> Infrastructure
    Infrastructure["ATLAS.Infrastructure\nEF Core, SQL Server,\nBCrypt, seeding"] --> Application
    Application["ATLAS.Application\nuse-case services,\nabstractions"] --> Domain
    Domain["ATLAS.Domain\nentities, enums,\nFineCalculator"]
```

| Layer | Responsibility | May reference |
|---|---|---|
| Domain | Entities, enums, pure rules (`FineCalculator`) | nothing |
| Application | Services for auth, catalog, members, loans, reservations, fines, dashboard, notifications, audit; interfaces (`IAtlasDbContext`, `IClock`, `IPasswordHasher`, `ICurrentUser`) | Domain, EF Core abstractions |
| Infrastructure | `AtlasDbContext`, migrations, BCrypt hasher, demo data seeder | Application |
| Desktop | Screens, dialogs, design tokens, composition root | Application, Infrastructure |

## Key design decisions

* **.NET 10, not .NET 8.** DevExpress 26.2.3 NuGet packages ship only `net462` and `net10.0(-windows)` assets.
* **Services take `IAtlasDbContext`** instead of a repository layer: fewer moving parts, and tests use the real services on EF InMemory plus real SQL Server.
* **Views never touch the database.** They call application services through `AppHost.RunAsync`, which creates a fresh DI scope (fresh `DbContext`) per operation, so screens never show stale tracked data.
* **Loans are transactional.** Checkout and return run in a transaction. A filtered unique index (`UX_Loans_ActivePerCopy`) is the final guard against two active loans for one copy; the service turns that violation into a friendly message.
* **Optimistic concurrency** through a `rowversion` column on every entity.
* **Money is `decimal(18,2)`**, rounded away from zero.
* **Books are archived, never deleted**, so loan history stays intact.
* **Audit log** receives actions, never passwords or hashes (covered by a unit test).
* **Screens are built in code** (no Designer files) so they are reviewable in pull requests.

## Request flow (check out a book)

```mermaid
sequenceDiagram
    participant V as LoansView
    participant S as LoanService
    participant DB as SQL Server
    V->>S: CheckoutAsync(barcode, memberId)
    S->>DB: load member, limits, fines, copy
    S->>S: apply rules (status, limit, overdue, fines, availability)
    S->>DB: BEGIN TRAN, update copy, insert loan, audit
    DB-->>S: commit (or unique-index violation)
    S-->>V: Result (success or message)
```
