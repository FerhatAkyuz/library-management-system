# Database design

SQL Server, created by EF Core migrations (`src/ATLAS.Infrastructure/Persistence/Migrations`).

```mermaid
erDiagram
    Users ||--o{ UserRoles : has
    Roles ||--o{ UserRoles : grants
    Books ||--o{ BookAuthors : written_by
    Authors ||--o{ BookAuthors : writes
    Categories ||--o{ Books : groups
    Publishers ||--o{ Books : publishes
    Books ||--o{ BookCopies : has
    BookCopies ||--o{ Loans : lent_in
    Members ||--o{ Loans : borrows
    Users ||--o{ Loans : issues
    Books ||--o{ Reservations : reserved
    Members ||--o{ Reservations : places
    BookCopies ||--o{ Reservations : held_for
    Loans ||--o{ Fines : incurs
    Members ||--o{ Fines : owes
    Fines ||--o{ FinePayments : paid_by
```

Also: `AuditLogs`, `Notifications`, `ApplicationSettings` (17 tables in total).

| Rule | Mechanism |
|---|---|
| One active loan per copy | unique filtered index `UX_Loans_ActivePerCopy` on `BookCopyId` where `ReturnedAtUtc IS NULL` |
| No duplicate ISBN | unique filtered index on `Books.Isbn` where `Isbn <> ''` |
| Unique barcode, member number, username, email, role name | unique indexes |
| No lost updates | `rowversion` column on every entity (`DbUpdateConcurrencyException`) |
| History is preserved | `Restrict` delete behaviour on loans, fines, reservations; books are archived |
| Money | `decimal(18,2)` |

Settings (defaults, editable in the app): loan period 14 days, max 5 active loans, max 2 renewals, fine 0.50 per day, grace 0 days, fine cap 50.00, block loans above 20.00 unpaid fines, reservation hold 3 days.
