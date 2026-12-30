# ATLAS Progress

ATLAS - Advanced Library Management System. C#, Windows Forms + DevExpress, SQL Server, EF Core, Clean Architecture.

## Phase status

| # | Phase | Status |
|---|-------|--------|
| 1 | Development environment verification | Done |
| 2 | Requirements and architecture design | Done |
| 3 | Visual design system | Done (tokens in code, docs/design-system.md) |
| 4 | Solution and project structure | Done |
| 5 | Database design | Done (17 tables, migration, integration tests) |
| 6 | Authentication and authorization | Done (auth, lockout, roles, setup) |
| 7 | Application shell and navigation | Done (FluentDesignForm + AccordionControl; not visually verified) |
| 8 | Dashboard | Done (KPIs, charts, lists; not visually verified) |
| 9 | Book inventory management | Done (service tests; UI not visually verified) |
| 10 | Member management | Done (service tests; UI not visually verified) |
| 11 | Loan and return management | Done (transactional, tested) |
| 12 | Reservation management | Done (tested) |
| 13 | Fine management | Done (tested) |
| 14 | Reporting | Partial (grid export, print preview; no XtraReport designs) |
| 15 | Analytics | Partial (descriptive charts) |
| 16 | Audit logging and notifications | Done (audit + in-app notifications) |
| 17 | Automated testing | Done for services and schema; no UI tests |
| 18 | Performance optimization | Not started |
| 19 | UI/UX refinement | Not started (needs visual review) |
| 20 | GitHub documentation and release | In progress (README, docs; no release tag) |

A phase starts only after the previous phase is approved.

## Architectural decisions

| Date | Decision | Reason |
|------|----------|--------|
| 2026-12-30 | Build verification runs on GitHub Actions (windows-latest) | WinForms/DevExpress need a Windows host; CI gives reproducible build evidence |
| 2026-12-30 | Target .NET 10 (net10.0-windows), not .NET 8 | DevExpress 26.2.3 NuGet packages ship only net462 and net10.0(-windows) assets; a net8.0 project fails with CS0433 |

## Verification log

Only results backed by an actual command or CI run are recorded here.

### 2026-12-30 - Environment check (GitHub Actions, windows-latest)

- Run 52752830948 (net10.0-windows probe, before fixing usings): DevExpress type conflict gone, only probe-code errors remained.
- Run 52753150088: build succeeded on net10.0-windows with DevExpress.Win.* 26.2.3 from nuget.org.
- Components found by reflection: FluentDesignForm, AccordionControl, NavigationFrame, GridControl, ChartControl, TileControl, LayoutControl, XtraForm, XtraMessageBox, SplashScreenManager, SearchControl, LookUpEdit, DateEdit, BarManager, XtraReport (15/15).
- Earlier net8.0 attempt (run 52752087295) reported green but the build had failed (CS0433); the workflow now fails on native command errors.
- SQL Server 2022 (16.0.4335.5) container started and answered `SELECT @@VERSION` in CI.
- CI has no DevExpress license key, so warning DX1001 is expected there (evaluation mode).
- Not yet verified: the author's local Visual Studio version, .NET SDK, DevExpress license file and SQL Server instance.

### 2026-12-30 - Local verification (author's machine)

- .NET SDKs listed: 9.0.305 and 10.0.405 (10.0.405 installed with winget); `dotnet new` also reported SDK 11.0.101 as default, so `global.json` pins the SDK to 10.0.x (rollForward latestFeature, no prerelease).
- Visual Studio Community 2026 18.13.2 installed, ".NET desktop development" workload checked in the installer; `devenv.exe` present. (`vswhere -requires` printed nothing; treated as an outdated vswhere, not as evidence either way.)
- Temporary probe (`dotnet new winforms -f net10.0` + `DevExpress.Win.Grid 26.2.3`, `dotnet build -c Release`): build succeeded with 1 warning (DX1001, no license key on the machine).
- Docker 29.9.2 present for the SQL Server container (set up in Phase 5).

### 2026-12-30 - Build and test evidence (GitHub Actions)

- Build of the full solution including ATLAS.Desktop (DevExpress 26.2.3): success on windows-latest.
- Unit tests: 32 passed. Integration tests on SQL Server 2022: 6 passed (run 52774908177 and later).
- UI preview run on the runner hung before producing screenshots (cause not confirmed; DevExpress evaluation notice suspected). An attempt to auto-close that notice was deliberately not made. Visual review therefore still has to be done by running the application.
