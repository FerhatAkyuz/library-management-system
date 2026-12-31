# ATLAS - Advanced Library Management System

A Windows desktop application for running a library: catalog, members, loans and returns, reservations, fines, reports and an audit trail. Built with C#, Windows Forms, DevExpress, SQL Server and Entity Framework Core using Clean Architecture.

## Features

| Area | What works |
|---|---|
| Sign-in | First-run administrator setup (no default password), BCrypt hashing, lock-out after 5 failed attempts (15 min), roles Administrator / Librarian / Staff, audit trail |
| Dashboard | KPI cards and charts from live database queries, upcoming returns, overdue alerts, recent activity |
| Books | Titles separated from physical copies, duplicate-ISBN protection, archive instead of delete, copy status (available, lost, damaged) |
| Members | Registration, search, suspend / activate / close |
| Loans | Transactional check-out and return, renewals, configurable rules (limit, overdue block, unpaid-fine block), late fines |
| Reservations | Queue per title, copy held on return, pickup expiry that passes the copy to the next member |
| Fines | Decimal amounts, partial payments, waiver (librarian/admin, reason required) |
| Reports | Loan history, overdue, fines, members, inventory with date filter, print preview, PDF / Excel / CSV export |
| Analytics | Descriptive charts only (loans per month/day, top titles, categories) |
| Settings | Rules editable in-app, user creation (administrator), demo data loader |
| UX | Light / dark theme, collapsible navigation, keyboard shortcuts |

## Tech stack

C# 14 / .NET 10 (`net10.0-windows`), Windows Forms, DevExpress WinForms 26.2.3, SQL Server 2022, EF Core 10 with migrations, BCrypt.Net-Next, xUnit, GitHub Actions.

.NET 10 is required because the DevExpress 26.2.3 packages do not ship a `net8.0` build.

## Architecture

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DATABASE.md](docs/DATABASE.md) (ER diagram) and [docs/design-system.md](docs/design-system.md).

```
src/ATLAS.Domain          entities, enums, pure rules
src/ATLAS.Application     use-case services and abstractions
src/ATLAS.Infrastructure  EF Core, migrations, BCrypt, seeding
src/ATLAS.Desktop         WinForms + DevExpress UI
tests/ATLAS.UnitTests     service tests (EF InMemory)
tests/ATLAS.IntegrationTests  schema and concurrency tests on real SQL Server
```

## Install and run (Windows)

Prerequisites: Visual Studio 2026 (".NET desktop development" workload) or the .NET 10 SDK, Docker Desktop, Git.

```powershell
git clone https://github.com/FerhatAkyuz/library-management-system.git
cd library-management-system
.\scripts\start-sql.ps1      # once: starts SQL Server in Docker, stores the connection string outside the repo
.\scripts\run.ps1            # builds and starts ATLAS
```

On the first start ATLAS applies the database migrations and asks you to create the administrator account. To fill an empty catalog with clearly artificial demo data, sign in as administrator and use **Settings > Load demo data**.

### Database setup and configuration

The connection string is read from, in this order: the `ATLAS_CONNECTION` environment variable, then `%AppData%\ATLAS\appsettings.Local.json`. Nothing secret is stored in the repository. To use another SQL Server, set `ATLAS_CONNECTION`.

### DevExpress licence

Without a licence key the application builds and runs in DevExpress evaluation mode and shows the evaluation notice (warning DX1001). Put your key in `%AppData%\DevExpress\DevExpress_License.txt` to remove it. DevExpress is commercial software and its licence is not part of this repository.

## Testing

```powershell
dotnet test tests/ATLAS.UnitTests
$env:ATLAS_TEST_CONNECTION = "<connection string of a throwaway SQL Server>"
dotnet test tests/ATLAS.IntegrationTests   # skipped when the variable is not set
```

GitHub Actions builds the solution on Windows, runs the unit tests, and runs the integration tests against a SQL Server 2022 container with a random password. Latest CI run counts at the time of writing: 32 unit tests and 6 integration tests passing.

## Known limitations

* The desktop screens compile and are covered by service tests, but they have not been verified visually in an automated way; layouts may need adjustment on first run.
* Reports are grid-based exports and print preview; designed `XtraReport` layouts are not implemented yet.
* Notifications are in-app only (no email or SMS).
* Package versions for Microsoft packages are floating within the 10.0 line; pin them with lock files before a production release.
* No installer or auto-update.
* English user interface only.

## Future improvements

Designed XtraReport templates, barcode scanner support, member self-service portal, email notifications, localisation, installer (MSIX), lock files and central package management.

## Screenshots

Screenshots will be added to `screenshots/` after the first visual review on a development machine.

## Licence

MIT, see [LICENSE](LICENSE). DevExpress components are licensed separately.

## AI features

All AI features run locally and are explainable; no external service or API key is used.

- **Assistant ("Ask ATLAS")** answers English and Turkish questions (overdue loans, fines, availability, who holds a book, statistics). It recognises intents with rules and answers from live database queries, so it never invents figures.
- **Recommendations**: hybrid recommender (TF-IDF content similarity over title, authors, category and themes, blended with co-borrowing similarity). Each result carries a human-readable reason.
- **Late-return risk radar**: transparent heuristic score computed from each member's loan history (not a trained model).

Settings -> "Reset and reload demo data" rebuilds a presentation-sized demo library (128 titles, 150 members, ~750 loans).
