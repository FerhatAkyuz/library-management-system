# ATLAS design system

Tokens live in `src/ATLAS.Desktop/Theme/AppTheme.cs`; screens must not hard-code colours.

| Token | Value | Use |
|---|---|---|
| Navy | `#0B1F3A` | brand panels |
| Electric Blue | `#2F6BFF` | primary actions, charts |
| Soft Violet | `#7C6BF2` | secondary accent |
| Success / Warning / Danger | `#16A34A` / `#F59E0B` / `#DC2626` | status |
| Light background / surface | `#F4F6FA` / `#FFFFFF` | light theme |
| Dark background / surface | `#0F1624` / `#172033` | dark theme |

* Font: Segoe UI. Base size 9.5pt, titles 18pt bold, KPI numbers 24pt bold.
* Skin: DevExpress WXI (light) and WXI "Darkness" palette (dark); the theme is stored per user in `%AppData%\ATLAS\ui.json`.
* Layout: 20px page padding, 12px gaps, 30px grid rows.
* Overdue rows are red, suspended members amber, archived books muted.
* Keyboard: F5 refresh, Ctrl+F search, Ctrl+1..4 jump to Dashboard, Books, Members, Loans.
