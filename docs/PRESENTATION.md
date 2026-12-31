# ATLAS - Presentation notes

## 1. One-minute pitch
ATLAS is a Windows desktop library management system: catalog, members, loans/returns, reservations, fines, reports, analytics, audit log and a local AI assistant. C# / .NET 10, Windows Forms with DevExpress, Entity Framework Core on SQL Server, Clean Architecture.

## 2. Architecture and encapsulation
```
ATLAS.Desktop (UI)  ->  ATLAS.Application (use cases)  ->  ATLAS.Domain (entities, rules)
        \                          ^
         -> ATLAS.Infrastructure (EF Core, SQL Server, BCrypt) implements Application interfaces
```
- **Domain**: entities, enums and pure rules (`FineCalculator`). Depends on nothing.
- **Application**: services (`LoanService`, `CatalogService`, `FineService`, `RecommendationService`, `AssistantService`...). They depend only on interfaces (`IAtlasDbContext`, `IClock`, `IPasswordHasher`, `ICurrentUser`), never on EF/SQL/WinForms.
- **Infrastructure**: `AtlasDbContext`, migrations, `BCryptPasswordHasher`, demo seeder.
- **Desktop**: views and dialogs only; every operation goes through `AppHost.RunAsync`, which opens a fresh DI scope and calls a service. No SQL or business rule lives in a form.
- **Encapsulation examples** (say these out loud): rules in one place (a loan limit lives in `LoanService`, not in a button); `Result<T>` instead of exceptions for expected failures; services are `sealed` with constructor-injected dependencies; the UI cannot reach the database directly; password hashing hidden behind `IPasswordHasher`; one shared `Ui` helper builds grids/buttons so styling is consistent.
- **Design points**: dependency inversion, dependency injection (Microsoft.Extensions.DependencyInjection), Result pattern, audit trail without secrets, optimistic concurrency (`rowversion`), filtered unique index so a copy can have only one active loan, archive instead of delete, BCrypt (work factor 12), lockout after 5 failed logins.

## 3. DevExpress components used
| Component | Where |
|---|---|
| `FluentDesignForm` + `AccordionControl` | main window with hamburger side menu (`MainForm`) |
| `GridControl` / `GridView` | every list (books, members, loans, fines...); row styling, search, export |
| `SearchControl` | live filtering of grids |
| `ChartControl` (Bar, Line, Doughnut series) | dashboard and analytics |
| `XtraTabControl` | AI Assistant tabs |
| `LookUpEdit`, `ComboBoxEdit`, `DateEdit`, `SpinEdit`, `MemoEdit`, `TextEdit`, `CheckEdit` | dialogs and forms |
| `SimpleButton`, `LabelControl`, `GroupControl`, `PanelControl` | layout and actions |
| `XtraForm`, `XtraUserControl` | dialogs and views |
| `XtraMessageBox` | confirmations and messages |
| Skins (WXI, dark palette), `WindowsFormsSettings` | theme switching |
| Grid export (PDF / XLSX / CSV) and `ShowPrintPreview` | reports |

## 4. AI features (honest description)
- **Ask ATLAS**: rule-based intent detection (English + Turkish) answering from live database queries. It never invents numbers.
- **Recommendations**: TF-IDF content similarity (title, authors, category, themes) blended with co-borrowing similarity; every result has a reason.
- **Late-return risk**: transparent formula, `100 x (late + 2 x overdue now + 0.3) / (loans + 2)`; High >= 45, Medium >= 20.
- Not an LLM and not a trained model; local, explainable, offline. Where to find it: left menu -> "AI Assistant", Books -> "Similar books (AI)", Members -> "Risk and picks (AI)".

## 5. Live coding: "add a button"
Open `src/ATLAS.Desktop/Views/MembersView.cs`; search for `LIVE DEMO`. 
1. Registration, directly below the similar line `AddButton("Risk and picks (AI)", Insight);`
```csharp
AddButton("Member count", ShowCount);
```
2. Handler, directly above the similar method `Insight`:
```csharp
private void ShowCount() => Ui.Info(this, $"Members: {_view.RowCount}");
```
Run (F5 / `.\scripts\run.ps1`): a "Member count" button appears in the Members toolbar. More ideas with the same pattern: `Ui.Info(this, $"Selected: {Selected?.FullName}")`; `_grid.ShowPrintPreview()`; `Ui.Safe(this, RefreshAsync)`.

## 6. Likely questions
- *Why Clean Architecture?* Business rules are testable without UI or database; 38+ unit tests run on in-memory EF, 6 integration tests run against real SQL Server in CI.
- *Why .NET 10?* The DevExpress version used only ships net462 and net10.
- *How is concurrency handled?* `rowversion` on every entity + a unique index for one active loan per copy.
- *Is the AI real?* Local explainable recommender + rule-based assistant + heuristic risk score; no external model.
- *Security?* BCrypt hashes, lockout, no secrets in repo, audit log, connection string kept outside git.
- *Known limits:* English UI, in-app notifications only, reports are grid exports, DevExpress trial dialog without a license.
