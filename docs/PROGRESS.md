# ATLAS Progress

ATLAS - Advanced Library Management System. C#, Windows Forms + DevExpress, SQL Server, EF Core, Clean Architecture.

## Phase status

| # | Phase | Status |
|---|-------|--------|
| 1 | Development environment verification | Awaiting approval |
| 2 | Requirements and architecture design | Pending |
| 3 | Visual design system | Pending |
| 4 | Solution and project structure | Pending |
| 5 | Database design | Pending |
| 6 | Authentication and authorization | Pending |
| 7 | Application shell and navigation | Pending |
| 8 | Dashboard | Pending |
| 9 | Book inventory management | Pending |
| 10 | Member management | Pending |
| 11 | Loan and return management | Pending |
| 12 | Reservation management | Pending |
| 13 | Fine management | Pending |
| 14 | Reporting | Pending |
| 15 | Analytics | Pending |
| 16 | Audit logging and notifications | Pending |
| 17 | Automated testing | Pending |
| 18 | Performance optimization | Pending |
| 19 | UI/UX refinement | Pending |
| 20 | GitHub documentation and release | Pending |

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
