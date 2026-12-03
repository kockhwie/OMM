# OMMv2 Copilot Continuation Handoff

**Prepared:** 2026-12-03 (Asia/Kuala_Lumpur)  
**Target:** Copilot / next coding agent taking over OMMv2 development  
**Repository:** `OMMv2` (`master`, dirty worktree with reviewed multi-market & trade-ledger work)

---

## 1. Mandatory Rules Before Any Edit

1. Read `AGENTS.md`, `docs/admin-multi-market-enhancement-plan-draft-v1.md`, `docs/handoff-market-adaptive-trade-fees-2026-12-03.md`, `docs/ui-form-standards.md`, and `docs/handoff-adaptive-form-system.md`.
2. **Never run `dotnet test` automatically.** Build with `dotnet build`, then give the user the exact `dotnet test` command to run manually.
3. **Never run `git commit`, `git push`, or destructive Git commands** (`git reset`, `git clean`, `git checkout --`) — preserve all in-progress worktree files.
4. **Never hand-write EF migrations or edit applied migrations.** `OMM.Public` (`ApplicationDbContext`) owns all shared & member migrations in the `public` schema (`dotnet ef migrations add <Name> --project OMM.Public --startup-project OMM.Public`). Keep `OMM.Admin/Data/MasterDataDbContext.cs` in sync for shared entities without creating Admin migrations for them.
5. **Do not apply migrations or run US seed scripts against production** without explicit user approval.

---

## 2. Current Status (Where We Left Off)

### Market-Adaptive Trade Costs (Tasks A–E): **Implemented**

| Task | Scope | Key Files | Status |
| --- | --- | --- | --- |
| **Task A** | Rule-driven `TradeCostCalculator` + tests | `OMM.Shared/Models/Finance/TradeCostCalculator.cs`, `OMM.Integration.Tests/TradeCostCalculatorTests.cs` | Implemented; user confirmed tests pass |
| **Task B** | `StockTrade` & `StockTradeFeeLine` entities, enums, EF config, migration | `OMM.Shared/Models/Finance/TradeLedgerContracts.cs`, `OMM.Public/Data/Entities/StockTradeEntity.cs`, `OMM.Public/Data/ApplicationDbContext.MemberData.cs`, `OMM.Integration.Tests/StockTradeModelTests.cs`, `20261203032244_AddStockTradeLedgerAndSnapshots` | Implemented; user confirmed tests pass; migration **not applied** |
| **Task C** | Declarative schedule/broker-plan resolver, snapshot materializer, WAC/P&L, `StockTradeService`, DI | `OMM.Shared/Models/Finance/TradeFeeScheduleContracts.cs`, `OMM.Shared/Finance/ITradeCostScheduleSource.cs`, `TradeCostWorkflowService.cs`, `StockTradeWacCalculator.cs`, `TradeCostServiceCollectionExtensions.cs`, `OMM.Public/Services/StockTradeService.cs`, `OMM.Integration.Tests/TradeLedgerServiceTests.cs` | Implemented; user confirmed tests pass |
| **Task D** | Reusable contextual trade form + `MineDetail` Trade Ledger tab & stock lookup enrichment | `OMM.Public/Components/Shared/Trades/StockTradeForm.razor`, `OMM.Public/Components/Pages/MineDetail.razor`, `OMM.Public/Models/KlseStock.cs`, `OMM.Public/Services/IKlseStockLookupService.cs`, `OMM.Public/Components/Shared/StockSearchPicker.razor` | Implemented; built cleanly (`0` warnings/errors) |
| **Task E** | Shared schedule/broker-plan entities, `EfTradeCostScheduleSource`, Admin CRUD + coverage UI, migration | `OMM.Shared/Models/Finance/TradeFeeScheduleEntities.cs`, `SecurityFinanceModelConfiguration.cs`, `OMM.Shared/Finance/EfTradeCostScheduleSource.cs`, `OMM.Admin/Components/Pages/Admin/TradeFeeSchedules.razor`, `OMM.Admin/Components/Layout/AdminLayout.razor`, `OMM.Integration.Tests/TradeFeeScheduleDbTests.cs`, `20261203080043_AddTradeFeeSchedulesAndBrokerPlans` | Implemented; user confirmed `TradeFeeScheduleDbTests` pass; migration **not applied** |

### Recent Post-Task-E Fix (Needs Fresh Rebuild After Running Apps Are Stopped)
- Added `.AsSplitQuery()` to the multi-collection `BrokerFeePlans` queries (`Include(PlanRules).Include(MarketChargeOverrides)`) in:
  - `OMM.Shared/Finance/EfTradeCostScheduleSource.cs`
  - `OMM.Admin/Components/Pages/Admin/TradeFeeSchedules.razor`
- **Why:** Silences EF Core warning `Microsoft.EntityFrameworkCore.Query[20504]` (`MultipleCollectionIncludeWarning`).
- **Verification note:** `OMM.Shared` compiled cleanly after adding `.AsSplitQuery()`, but copying `OMM.Shared.dll` into `OMM.Admin` / `OMM.Public` failed with `MSB3027`/`MSB3021` because `OMM.Admin` and `OMM.Public` were running locally and locking `bin/Debug/net10.0/OMM.Shared.dll`. **First step on takeover:** ask the user to stop running `OMM.Admin`/`OMM.Public` (if still running) and run a clean build to confirm `0 Warning(s), 0 Error(s)`.

### Unrelated Test Fix Applied
- Fixed `OMM.Integration.Tests/SubscriptionLifecycleProcessorTests.cs` line 115 (`Assert.ThrowsAsync<InvalidOperationException>` → `Assert.ThrowsAnyAsync<InvalidOperationException>`) because `ProcessLifecycleAsync` throws the `internal` subclass `SubscriptionLifecycleJobAlreadyRunningException`. User confirmed passing.

---

## 3. Environment Variables & Database State

- **New environment variables needed for Production:** **None.** All new features use existing `DefaultConnection` (`ConnectionStrings__DefaultConnection`) and existing app settings.
- **Database migrations:** Five `OMM.Public` migrations exist in the worktree and have **not** been applied yet:
  1. `20261201094659_ShareCurrencyMasterEntity`
  2. `20261202040402_AddStockAliasesAndDividendTaxFoundation`
  3. `20261202045632_AddDividendReceiptHistory`
  4. `20261203032244_AddStockTradeLedgerAndSnapshots`
  5. `20261203080043_AddTradeFeeSchedulesAndBrokerPlans`
- `OMM.Public/Program.cs` calls `TryInitializeDatabaseAsync<ApplicationDbContext>`, which runs EF migrations on startup in environments where `Database:AutoMigrate` / startup initialization is enabled; for local staging, verify/apply with `dotnet ef database update --project OMM.Public --startup-project OMM.Public`.
- **US reference/security seed:** `docs/seed_crystal_ball_master_data.pgsql` has been corrected in the worktree but **not** applied to local or production. Do not apply without explicit user review.
- **Note on build environment:** Use `$env:DOTNET_CLI_HOME = "$PWD\.dotnet-cli-home"` (already ignored in `.gitignore`) when running `dotnet build` or `dotnet ef`. Do **not** commit `.integration-build-diagnostic.log`.

---

## 4. Recommended Next Tasks (In Priority Order)

1. **Confirm clean build & local DB rollout:**
   - Rebuild `OMM.Integration.Tests` (`dotnet build OMM.Integration.Tests/OMM.Integration.Tests.csproj --no-restore -m:1`) after running apps are stopped to confirm the `.AsSplitQuery()` edit builds cleanly across all 4 projects.
   - With user approval, apply the 5 pending `OMM.Public` migrations to the local DB and run browser QA on:
     - `OMM.Admin`: `/admin/trade-fee-schedules` (create a market rule & broker plan with `PassThrough`/`Absorbed`/`Custom`), `/admin/dividend-tax-rules`, `/admin/klse-stocks`.
     - `OMM.Public`: `/mines/{id}` (`MineDetail` Trade Ledger tab + `StockTradeForm` modal for Bursa whole-share and US fractional/FX snapshot flows).
2. **Continue remaining `docs/admin-multi-market-enhancement-plan-draft-v1.md` work items:**
   - **AMM-008a / AMM-008b:** Admin-managed effective-dated FX rate table + form prefill by trade/valuation date + shared profile-currency display conversion across Mines, Burdens, Income, and Expenses.
   - **AMM-006 / AMM-010:** Extend `StockSearchPicker` / `AddMineModal` so `MineType.StocksUs` also uses the unified multi-market picker (replacing the legacy manual MYR-only US block) and persists `StockId` / opening-balance `StockTrade` on creation.
   - **AMM-004 / AMM-005:** Security type, listing-version history, and reviewed bulk CSV import workflow (`Append` / `Upsert` / `Full reconcile`).
   - **AMM-009 / AMM-012 / AMM-013 / AMM-015:** `StockPriceObservation` + member valuation overrides, optional logo/website metadata (after Render persistence check), Admin coverage view, and manual non-catalogued investment positions.
