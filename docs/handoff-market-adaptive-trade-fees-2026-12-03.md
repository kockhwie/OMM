# OMMv2 Handoff: Market-Adaptive Trade Costs

**Prepared:** 2026-12-03 (Asia/Kuala_Lumpur)  
**For:** Antigravity / Copilot or another implementation agent  
**Status:** Product design is agreed. Tasks A–E (shared calculator + tests, `StockTrade` / `StockTradeFeeLine` persistence & unapplied migration `20261203032244_AddStockTradeLedgerAndSnapshots`, shared rule/snapshot/FX/WAC services & `StockTradeService`, reusable `StockTradeForm.razor` integrated into `MineDetail.razor`, and Admin `MarketTradeFeeRule` / `BrokerFeePlan` persistence, `EfTradeCostScheduleSource`, unapplied migration `20261203080043_AddTradeFeeSchedulesAndBrokerPlans`, and `TradeFeeSchedules.razor`) are implemented and verified by user `dotnet test` runs. Local migration application and browser QA remain.

## Read first

1. `AGENTS.md` — mandatory placement, migration, account-component, and verification rules.
2. `docs/admin-multi-market-enhancement-plan-draft-v1.md` — authoritative product decisions. Read Sections 2, 4, 7, 8, 9, 10, 11, and 12 before changing code.
3. `docs/ui-form-standards.md` — mandatory Public form primitives/copy rules.
4. `docs/handoff-adaptive-form-system.md` — current Add Mine component and data-model context.
5. The files named in “Current code state” below.

Do not assume prior agents' uncommitted changes are yours. The worktree is intentionally dirty and contains other in-progress multi-market, alias, currency, dividend-tax, login, and Admin work. Preserve unrelated changes.

## Product decisions — already agreed; do not reopen

### What the member should experience

- A member selects a security first. OMM uses the security's listing market and native currency to adapt the trade-cost portion of the form.
- The member does **not** choose a “Malaysia form” or “US form.” There is one shared trade flow.
- A Bursa/KLSE security shows only familiar Bursa/MYR costs, such as brokerage, SST, clearing fee and stamp duty. It must not show SEC, FINRA, ADR, USD, or US-broker terminology.
- A US security shows only relevant USD/US costs, such as broker commission/platform/FX charges and, for a sell where applicable, SEC/FINRA pass-through charges. It must not show stamp duty, clearing fee, or Bursa labels.
- Keep shared details common: buy/sell, trade date, quantity, native price, broker/platform, and FX snapshot.
- An advanced **“Match my contract note”** area lets the member:
  1. accept the OMM estimate;
  2. adjust individual fee lines; or
  3. enter one final/all-in manual fee total for historical trades or a missing breakdown.
- The member-provided final amount is authoritative. Once saved, it is an immutable historical snapshot; future Admin rule/profile updates must never recalculate old trades.

### How the data should work

- There is one shared `StockTrade` ledger, not separate Malaysian and US ledgers. Quantity is decimal; enforce whole Bursa shares at application validation, not in the schema.
- Record buy/sell rows; corrected/deleted rows are voided rather than physically deleted. Portfolio calculations use weighted-average cost (WAC), including partial sales and recalculation after voiding.
- Preserve native currency and the applied FX-rate snapshot on a trade. Profile currency changes display only; it does not mutate financial history.
- Admin data is only an optional estimate source:
  - **Market/regulatory templates** hold effective-dated charge rules, e.g. Bursa standard charges or US SEC/TAF.
  - **Broker/platform plans** hold commission and plan-specific rules, e.g. HLeBroking Value Trade / Flexi Trade / Power Trade.
  - For every market charge, a broker plan explicitly declares **Pass through**, **Absorbed**, or **Custom**. Do not assume every broker bills every regulatory charge.
- Fee rules must be declarative: basis (`percentage of trade value`, `per unit`, or `fixed`), side (`buy`, `sell`, `both`), minimum, maximum/cap, rounding, effective date, currency, market, and optional security type.
- Never hard-code Malaysia/US logic into the calculation engine or create duplicated country-specific Add Mine forms.
- Keep account transfer/wire/ACATS fees outside a trade cost. Treat ADR custody deductions as dividend/corporate-action deductions, not buy/sell charges.
- Do not add a real-time finance provider. Admin-managed periodic prices and data remain in scope; CB-108 and CB-304 are deferred.

### Known examples that the model must express

| Market / plan | Rules to be representable |
| --- | --- |
| Bursa market reference | Stamp duty, clearing fee, SST based on brokerage, each with appropriate cap/rounding/effective date. |
| HLeBroking Value Trade | Brokerage 0.08% of contract value, minimum RM8. |
| HLeBroking Flexi Trade | Cash-upfront route can use 0.08%; excess-limit route has contract-value tiers (≤RM100,000: 0.38%; >RM100,000: 0.18%) plus appropriate minimum. Model it as separate plan conditions/rules, not an unlabelled free-text percentage. |
| US sell-side reference | SEC Section 31: percentage of sale value, sell only, rounded up to cents; FINRA TAF: per-share, sell only, with minimum and cap. Rates must be effective-dated and Admin-maintained because they change. |

## Current code state

### New, uncommitted files from this slice

| File | Purpose | State |
| --- | --- | --- |
| `OMM.Shared/Models/Finance/TradeCostCalculator.cs` | Market-neutral calculation primitives: side applicability, percentage/per-unit/fixed/block/dependent-line basis, minimum, cap, rounding (ceiling and nearest), line items and total. | Updated (Task C); compiled. |
| `OMM.Shared/Models/Finance/TradeLedgerContracts.cs` | Shared ledger/snapshot enums (`StockTradeEntryType`, `StockTradeStatus`, `TradeFeeEntryMode`, `TradeFeeLineSource`, `TradeFxSourceKind`). | Added (Task B); compiled. |
| `OMM.Shared/Models/Finance/TradeFeeScheduleContracts.cs` | Declarative market fee rules, explicit broker-plan conditional routes & value tiers, market charge treatments (`PassThrough`/`Absorbed`/`Custom`), and snapshot contracts. | Added (Task C); compiled. |
| `OMM.Shared/Finance/ITradeCostScheduleSource.cs` | Schedule catalog source abstraction (`EmptyTradeCostScheduleSource` fallback + `InMemoryTradeCostScheduleSource`). | Added (Task C); compiled. |
| `OMM.Shared/Finance/TradeCostWorkflowService.cs` | Effective-dated rule/profile resolution, `TradeCostCalculator` orchestration, and immutable fee snapshot materialization. | Added (Task C); compiled. |
| `OMM.Shared/Finance/StockTradeWacCalculator.cs` | Pure WAC and estimated realized gain/loss calculation across active trades (recalculates on partial sells and voids). | Added (Task C); compiled. |
| `OMM.Shared/Finance/TradeCostServiceCollectionExtensions.cs` | `AddSharedTradeCostServices()` DI registration wired into `OMM.Public/Program.cs` and `OMM.Admin/Program.cs`. | Added (Task C); compiled. |
| `OMM.Public/Data/Entities/StockTradeEntity.cs` | Member-owned `StockTradeEntity` and `StockTradeFeeLineEntity` with decimal quantity, fee lines/manual-total mode, void history, and immutable FX snapshot fields. | Added (Task B); compiled. |
| `OMM.Public/Services/StockTradeService.cs` | Member trade ledger service: estimate, record (with Bursa whole-share validation & FX snapshot), void, atomic replace, and position ledger/WAC queries. | Added (Task C); compiled. |
| `OMM.Public/Data/ApplicationDbContext.MemberData.cs` | EF Core mappings, check constraints, indexes, and composite ownership FKs for `StockTrade` and `StockTradeFeeLine`. | Updated (Task B); compiled. |
| `OMM.Public/Data/Migrations/20261203032244_AddStockTradeLedgerAndSnapshots.*` | EF CLI additive migration (`StockTrade`, `StockTradeFeeLine`) and updated `ApplicationDbContextModelSnapshot.cs`. | Generated (Task B); **not applied**. |
| `OMM.Integration.Tests/TradeCostCalculatorTests.cs` | Focused unit tests for sell-only/buy-only rules, min/cap clamping, rounding modes, input non-mutation, and Bursa-like vs. US sell-like rule sets. | Verified passing by user. |
| `OMM.Integration.Tests/StockTradeModelTests.cs` | EF model verification for `StockTradeEntity` and `StockTradeFeeLineEntity`. | Verified passing by user. |
| `OMM.Public/Components/Shared/Trades/StockTradeForm.razor` | Reusable contextual trade-entry component (`omm-form-*`, `dc-currency-group`), market-adaptive cost panel, "Match my contract note" lines/total, FX snapshot, and review summary. | Added (Task D); compiling. |
| `OMM.Public/Components/Pages/MineDetail.razor` | Added **Trade Ledger** tab (WAC/cost-basis/P&L KPIs, active & voided trade rows, inline void action) and **Record Trade** modal using `StockTradeForm`. | Updated (Task D); compiling. |
| `OMM.Public/Models/KlseStock.cs`, `IKlseStockLookupService.cs`, `StockSearchPicker.razor` | Added `ExchangeCode` and `CountryCode` to stock lookup and picker badges. | Updated (Task D); compiling. |
| `OMM.Integration.Tests/TradeLedgerServiceTests.cs` | Task C tests covering Bursa/HLeBroking Value & Flexi routes/tiers, US SEC/TAF effective dates & broker treatments, overrides/manual totals, WAC + void recalculation, and `StockTradeService`. | Verified passing by user. |
| `OMM.Shared/Models/Finance/TradeFeeScheduleEntities.cs` | Shared `MarketTradeFeeRuleEntity`, `BrokerFeePlanEntity`, `BrokerFeePlanRuleEntity`, and `BrokerFeePlanMarketOverrideEntity`. | Added (Task E); compiled. |
| `OMM.Shared/Finance/EfTradeCostScheduleSource.cs` | DB-backed `ITradeCostScheduleSource` shared by `ApplicationDbContext` and `MasterDataDbContext`. | Added (Task E); compiled. |
| `OMM.Admin/Components/Pages/Admin/TradeFeeSchedules.razor` | Admin CRUD for effective-dated market templates, broker plans (routes/tiers/`PassThrough`/`Absorbed`/`Custom`), and aggregate schedule coverage. | Added (Task E); compiled. |
| `OMM.Public/Data/Migrations/20261203080043_AddTradeFeeSchedulesAndBrokerPlans.*` | EF CLI additive migration for trade-fee schedule/broker-plan tables and updated `ApplicationDbContextModelSnapshot.cs`. | Generated (Task E); **not applied**. |
| `OMM.Integration.Tests/TradeFeeScheduleDbTests.cs` | Verifies shared Public/Admin schema mappings and `EfTradeCostScheduleSource` resolution. | Verified passing by user. |
| `docs/admin-multi-market-enhancement-plan-draft-v1.md` | Updated decisions and AMM-011a tracker item. | Updated; uncommitted. |

### Calculator contract already added

`TradeCostCalculator.Calculate(TradeSide side, decimal tradeValue, decimal quantity, IEnumerable<TradeCostRule> rules)` returns `TradeCostEstimate`.

- `TradeCostRule` supports code, user-facing label, calculation basis, rate/amount, applies-to side, optional minimum/maximum, and rounding.
- Current rounding options are `None`, `UpToCent`, and `UpToWholeCurrencyUnit`.
- This is intentionally in `OMM.Shared`, per `AGENTS.md`, because Public trade forms and Admin future schedule maintenance both need it.
- It is only a pure calculation primitive. It does **not** define persistence, broker profile selection, FX, tax-on-brokerage dependency, or UI behavior yet.

### Important limitation in the existing Add Mine form

`OMM.Public/Components/Shared/Mines/AddMineModal.razor` already has separate display blocks for `MineType.Stocks`/`Reit`/`Etf` and `MineType.StocksUs`, but they are legacy summary-holding entry fields:

- Bursa uses `StockSearchPicker` and captures summary shares, average cost, current price, and yield.
- US uses manual ticker/exchange entry and currently calls itself “Manual MYR Tracking.”
- Neither path persists a trade history, fee breakdown/override, broker plan, FX snapshot, or listing `StockId`.
- `MineMetadata.SharesOwned` is currently `int?`, which conflicts with intended US fractional shares. Do not casually change it in-place without a migration/compatibility plan; the new `StockTrade` ledger should use `decimal` quantity from the beginning.

Do not wire the calculator directly into this legacy summary modal as if that completed the ledger work. First establish the persistence contract and a dedicated shared trade-entry component/service; then decide how Add Mine creates an opening-balance trade or links to the new flow.

## Required next implementation sequence

Work sequentially. Only one agent should own Public EF migrations at a time.

### Task A — Verify and extend the shared calculator with tests

1. Ask the user for permission before running `dotnet test`.
2. Run the focused `TradeCostCalculatorTests` test and repair any compile/test issue.
3. Add small tests before implementation for:
   - buy rules exclude sell-only charges;
   - minimum and cap behavior;
   - each rounding behavior;
   - no rule mutates input; and
   - a simple Bursa-like fee set vs a US sell-like fee set.
4. Keep the calculator purely rule driven. Do not bake in country names or live fee rates.

### Task B — Design and implement shared persistence contracts

Before creating schema, inspect current `ApplicationDbContext`, existing public entities, identity relationships, and all unapplied migrations. Then add only the minimum normalized Public-owned entities needed for:

- `StockTrade` — member, stock/catalogue link where applicable, trade side/date, decimal quantity, native price/currency, status/void audit fields, and opening-balance support;
- trade fee snapshot / fee lines — calculation/manual mode, copied rule/profile identity where available, user-facing label, amount, native currency, source/override indication; and
- FX snapshot fields on a trade, or a clear FK/snapshot design that cannot rewrite history.

For the first migration, include actual saved fee amounts and applied FX data; schedule/profile CRUD can follow. Do not invent a duplicate currency table or an Admin migration stream. `OMM.Public` owns migrations for shared/member public-schema tables.

Use EF CLI to generate the additive migration. Never hand-write a migration, never alter an existing migration, and commit migration `.cs`, `.Designer.cs`, and snapshot together when the user is ready to commit. Do **not** apply database migrations unless the user explicitly requests it.

### Task C — Shared services and ledger calculations

Add a shared/domain-oriented service or contract (placement per `AGENTS.md`) that:

- resolves active effective-dated rules/profile defaults for a selected market/security/trade date;
- feeds declared rules into `TradeCostCalculator`;
- accepts member overrides/one-total manual entry;
- materializes immutable snapshot lines; and
- calculates/recalculates WAC and estimated realised gain/loss from active trades.

Keep broker-plan conditional routes explicit rather than a generic opaque text field. It is acceptable for initial release to have no Admin broker profile configured: the member must still be able to enter final actual fees manually.

### Task D — Public UI: one contextual trade form

Build one reusable interactive component for adding a stock trade (or an opening balance), then integrate it with Add Mine/Mines only after Task B/C persists correctly.

Suggested layout:

```text
Trade details
  Buy / Sell · Trade date · Quantity · Price · Broker/platform

Costs & fees (market-specific)
  Bursa selected → Bursa/MYR labels only
  US selected    → US/USD labels only

  [Use OMM estimate] [Match my contract note]
  Advanced: editable line items OR one total fee

FX (only when needed)
  Prefilled dated rate · editable actual rate · provenance

Review and save
```

Use `docs/ui-form-standards.md`: `omm-form-section`, `omm-form-field`, `omm-form-label`, `omm-form-help`, `omm-form-grid`, and `dc-currency-group`. Keep labels currency-neutral when possible, put codes in adornments, place errors adjacent to fields, and make the responsive layout stack naturally.

### Task E — Admin schedule/profile maintenance

Only after the persistence/service contract exists:

- add Admin management for market/regulatory templates and optional broker plans;
- use clear human labels and dropdowns/radios — no free-form jurisdiction/holder-code style inputs for a normal business user;
- date every rule; source URL/note is strongly recommended;
- explain pass-through / absorbed / custom choices in the UI;
- display coverage/missing schedules but do not expose member-private trade data.

## Existing plan and repository context

- The main product plan is `docs/admin-multi-market-enhancement-plan-draft-v1.md`.
- `AMM-007`: ledger, decimal quantities, fee snapshots, WAC, P/L, soft void.
- `AMM-008a`: FX reference and editable per-trade FX snapshots; this is a dependency of complete trade entry.
- `AMM-011`: Admin effective-dated fee defaults.
- `AMM-011a`: new tracker item for the shared calculator and market-adaptive cost-panel contract.
- US venue scope is NYSE, Nasdaq, NYSE American/AMEX, and NYSE Arca. OTC remains manual-only/out of the initial catalogue.
- The local database and production are stated by the user to match. The corrected US seed source is not applied; do not apply it without a reviewed rollout.
- Existing `StockAlias`, dividend component/tax-rule, currency consolidation, and Admin catalogue work are in the dirty tree; read the plan before touching them.

## Verification and environment rules

- The user has explicitly provided a local PostgreSQL connection string in conversation, but do not put it into source files or this document.
- Do **not** run `dotnet test` automatically. Ask the user first. The current focused calculator test has not run.
- Builds are allowed but their environment may require a workspace-local `DOTNET_CLI_HOME` or elevated execution because sandboxed `dotnet` has failed reading the telemetry registry. Do not claim a build passed unless output shows the final success summary.
- Never run `git commit`, `git push`, destructive Git commands, or apply a database migration without explicit user direction.
- Run `git diff --check` and report `git status --short` before handoff/completion. The dirty worktree contains unrelated changes; do not reset/clean it.

## Suggested prompt for the next agent

> Read `AGENTS.md`, `docs/handoff-market-adaptive-trade-fees-2026-12-03.md`, `docs/admin-multi-market-enhancement-plan-draft-v1.md`, `docs/ui-form-standards.md`, and `docs/handoff-adaptive-form-system.md` before editing. Continue only the Market-Adaptive Trade Costs work. Preserve all unrelated dirty changes. Start with Task A: inspect and run the focused `TradeCostCalculatorTests` only after asking the user for approval. Then execute Tasks B–D in dependency order. Public owns any shared/member EF migration; generate it only through EF CLI and do not apply it. Build one shared, rule-driven ledger/cost flow and one contextual member UI; do not duplicate Malaysia/US forms or hard-code fees. At each handoff report files changed, migrations generated/applied, tests/builds actually run, assumptions, and next safe task.

## Current verification truth

- User confirmed `TradeCostCalculatorTests`, `StockTradeModelTests`, `TradeLedgerServiceTests`, `TradeFeeScheduleDbTests`, and `SubscriptionLifecycleProcessorTests` passed.
- `OMM.Shared`, `OMM.Admin`, `OMM.Public`, and `OMM.Integration.Tests` built cleanly (`0 Warning(s)`, `0 Error(s)`) with `No changes have been made to the model since the last migration.`
- Migrations `20261203032244_AddStockTradeLedgerAndSnapshots` and `20261203080043_AddTradeFeeSchedulesAndBrokerPlans` were generated via EF CLI and have **not** been applied to any database.
- Next safe task: Review/apply pending `OMM.Public` migrations locally and perform browser QA on Public (`MineDetail` / `StockTradeForm`) and Admin (`TradeFeeSchedules`).
