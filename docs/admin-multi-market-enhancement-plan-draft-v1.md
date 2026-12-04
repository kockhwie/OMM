# Admin Multi-Market Enhancement Plan (Draft v1)

**Status:** Product coverage catalogue reconciled with the implemented code paths and known rollout gaps. The local reference-data seed was verified on 2026-12-04; it contains 38 Nasdaq and 85 NYSE US listings, with no AMEX or NYSE Arca listings. The two `5235SS` rows are intentional constituent-name representations of one stapled security. User-facing code paths are implemented for the shared stock ledger, dated FX and valuations, trade-cost schedules, and manual investment history; generated migrations remain unapplied and browser review remains. AMM-018 includes calculator component breakdown, member receipt capture/history, shared validation, and an Admin rule-maintenance page; actual withholding and optional treatment snapshots are retained. Member selection from the Admin rule catalogue and browser review remain.
**Last updated:** 2026-12-05 (drafted 2026-12-02)
**Scope:** Complete the agreed listed-security scope for Bursa Malaysia and major US venues, including Admin master data, member trade history and valuation, multi-currency portfolio display, and CrystalBall data coverage. Other products and gaps remain explicitly classified in the coverage catalogue; keep the model ready for later markets without rolling out other countries in this plan.

## 1. Purpose

Make Admin capable of maintaining the Malaysian and US securities that OMM members can hold, while keeping the current curated-data approach. OMM does not need real-time finance tracking for this work. Admin should make existing master data easier to maintain, import, validate, and use consistently across Public and CrystalBall.

This plan extends existing OMM capabilities. It does not propose a second security catalogue, currency master, company-mapping tool, price source, or parallel implementation of business rules.

## 2. Product and architecture decisions already agreed

- Deliver the agreed Bursa listed-security scope and major US listed-security scope. Initial US venues are NYSE, Nasdaq, NYSE American (AMEX alias), and NYSE Arca; OTC Markets are excluded from the initial catalogue rollout. Keep the model country/market-neutral for future additions, but defer Singapore, Taiwan, and other market rollouts.
- Use the existing country-aware `Sector` and `SubSector` tables for each country's classification. Do not add a `SectorCrosswalk` table now. Defer cross-country comparison mappings unless a concrete CrystalBall feature requires them.
- Market data remains Admin-managed and manually imported/maintained. A live finance provider is not required.
- CB-108 (finance data provider) and CB-304 (external-data degradation) remain deferred for budget reasons.
- Existing countries, exchanges, markets, sectors, subsectors, stocks, currencies, holdings, and CrystalBall mappings are authoritative. Extend them where needed; do not create competing copies.
- Keep exactly one active catalogue row for the current version of a listing. When a listing's agreed version-defining details change, retain the previous row as inactive history with an effective/change date, a clear note (for example, “Company name changed on YYYY-MM-DD”), and a link to the successor row. Do not hard-delete superseded rows; preserve references from historical holdings/trades. The boundary between a listing-version change and an ordinary metadata correction is an implementation decision to settle in Phase 0 before schema/import behavior is finalized.
- Use one normalized `StockAlias` table for alternate searchable names, localized labels, and component-name searches. Aliases point to the canonical `Stock` row and never create another security/listing. Real-world listing changes still use inactive historical Stock versions and successor links; aliases supplement that version history rather than replace it. Search results are grouped by canonical StockId and show the current official listing once, with the matched alias as context.
- User profile country and currency provide defaults and select the primary reporting/display currency. A selected instrument's listing market and currency determine the security's native denomination.
- Preserve transaction and valuation amounts in their original currency. Convert for display using dated FX; changing profile currency changes presentation, not saved financial records.
- Record each stock buy/sell as a dated transaction. Preserve corrected/deleted transactions as voided history rows rather than physically deleting them.
- Name the member trade ledger `StockTrade`. Use decimal quantity; enforce Bursa whole-share rules in application validation where applicable. Use weighted-average cost (WAC) for portfolio tracking and show estimated realized gain/loss; voiding a trade preserves its row and recalculates the active ledger.
- Save actual fee values and FX rate snapshots on trades from the first trade-entry release. FX rate lookup/snapshot support must be ready before or alongside trade entry. Admin fee schedules can follow later because members may enter actual fees.
- Keep dated shared stock-price observations separate from trade entry. They improve valuation history but are not a prerequisite for recording trades.
- Treat `StockPriceObservation` as the dated shared-price history. Keep `Stock.CurrentPrice` temporarily as a compatibility/latest-price projection while existing readers migrate; remove it only after all readers and imports use observations.
- Admin price imports are shared reference data. A member's manual or backdated valuation belongs to that member's holding and never changes the Admin price.
- Admin fee schedules prefill transaction forms. Members can change the fee values/rates or enter a single total; save the applied values on the transaction so later schedule changes do not rewrite history.
- The Add Mine / trade-entry experience is market-adaptive. After a member selects a security, the shared form determines its market and native currency, then renders only that market's cost fields: Bursa users see MYR brokerage, SST, clearing fee and stamp duty; US users see USD broker costs and applicable sell-side regulatory charges. Do not expose US terminology to a Bursa-only investor, or Bursa terminology to a US trade.
- Keep one shared trade form, ledger, fee engine and historical snapshot model. Market-specific sections are configuration-driven panels within that form, never duplicated Malaysia/US transaction implementations.
- Treat market/regulatory charges as effective-dated reference templates and broker/platform charges as optional broker-plan profiles. A profile may pass through, absorb, or override a market charge. Members can always accept the calculated estimate, edit individual fee lines, or enter one final total from the contract note; the saved trade retains the final manual/calculated snapshot.
- Keep account-transfer charges outside the trade-cost panel. Record ADR custody deductions with dividend/corporate-action receipts rather than treating them as buy/sell fees.
- Model announced distributions as a parent event with one or more typed components, each with gross amount per share, currency, relevant dates, and source/classification metadata. Do not encode stapled-security distributions as fixed REIT/non-REIT columns. Keep event totals derived from the components.
- Keep dividend tax treatment data-driven and effective-dated by jurisdiction, distribution classification, and applicable holder category. Preserve the applied treatment/rate/method and actual withheld/net values with any recorded receipt; never hard-code the current 10% or 0% assumptions. The initial component-aware calculator may show gross component and total values; a personalized annual tax-liability engine is out of scope until separately defined.
- Stock logos are JPG/PNG assets served at `/img/stocks/{stockId}`; company website is optional. Render's documented local filesystem is ephemeral, so persist logo bytes with shared master data rather than writing uploads to `wwwroot`.
- Maintain the broader product coverage catalogue in Section 4 by country, category, and product, with current capability and target/roadmap status. Keep this product-level view distinct from operational venue/listing counts and database reference rows.
- Offer a clearly labeled manual-investment fallback for items outside the supported security catalogue. It has a member-owned position and simple buy/sell history; it must reuse shared transaction/FX rules and must not create shared catalogue entries implicitly.
- Follow DRY: implement shared rules once behind reusable services/contracts, and have Admin screens, import workflows, and any APIs call those same operations.
- API endpoints are added where a real integration/client boundary benefits from them. This work does not require every Blazor screen to call its own app over HTTP.
- Do not change or remove an already-scaffolded or applied EF migration. When schema changes are approved, generate an additive migration with EF CLI and commit the migration, designer, and snapshot together.

## 3. Current implementation inventory

| Area | Present in repository | Review point |
| --- | --- | --- |
| Country/exchange/market/sector administration | `MarketsAndSectors` manages the shared master data | Confirm US reference rows exist in the target database; repository EF seed currently seeds Malaysia only |
| US reference/security seed | Corrected working-copy seed defines US-owned sector trees and all four agreed venues, but the local/prod-matching baseline has no US rows and the script is not applied | Review and apply only through a separately reviewed rollout; use the corrected source and verify the resulting reference rows |
| Stock entity | `Stock` has MarketId, Currency, sector/subsector, identifiers, activity, and optional fundamentals | No explicit security type (common stock, ADR, ETF, REIT); inspect EF and live database listing-identity constraints and duplicates before proposing changes |
| Admin stock catalogue | `/admin/klse-stocks` supports stock search, Country → Exchange → Market and sector/status filters, CRUD, active-currency selection, and a shared current price | Country/sector rules and currency default/validation are generalized; verify US behavior after the corrected seed is applied; current prices still need dated history and freshness |
| Currency data | Existing currency master contains MYR, SGD, USD, and EUR | Admin now maps the same shared `Currency` entity/table for listing choices; no duplicate currency table or management screen |
| Member holdings | `MineType` includes Stocks and StocksUs; stock metadata has symbol, exchange, shares, current price, and purchase price | Holdings are summary-style records today; no buy/sell trade ledger or dated FX snapshot is identified; integer quantity metadata conflicts with the US fractional quantity input |
| Member stock lookup | `IKlseStockLookupService` reads and caches active stock rows; shared picker is used by the dividend calculator and other pages | Generalize one lookup for all supported markets; results need exchange, currency, type, and optional logo/website context |
| Member price | `MineMetadata.CurrentSharePrice` is separate from shared `Stock.CurrentPrice` | Formalize member-specific dated valuation history, price source, override/reset behavior, and distinction from trade price |
| Portfolio currency handling | Member records carry currencies; dashboard currently avoids aggregating mixed currencies | Convert current totals and displays to profile reporting currency through one shared dated-FX service; preserve native values and historical transaction rates |
| Trading costs | No shared dated fee schedule and trade fee history identified | Admin defaults must support market/security-specific rules; the member flow must reveal only the selected market's cost fields; user actual/overridden fee amounts and input mode belong on each trade |
| CrystalBall company exposure mappings | Admin can maintain company/scenario mappings; retrieval joins stock records and mappings | Add coverage visibility to the existing tools rather than making another mapping editor |

Repository inventory does not prove which seed/import scripts have run in a live database. Phase 0 verifies target-environment state before any data writes.

## 4. Product coverage catalogue (current OMM vs proposed scope)

This is a product coverage inventory for roadmap and marketing review, not a claim that every feature or data set is deployed. “Structured flow” means OMM has product-specific member entry or record functionality in code; it does not imply that pending migrations have been applied, every market listing is available, or live institution/market-data connections exist. “Manual only” means a value can be represented through the generic manual-position flow without product-specific calculations. Current capability notes separate implemented code from known data and rollout limitations. Target status describes this Admin/multi-market plan only. Do not create another market/security master table solely to store these roadmap labels. If an Admin view is needed, it should render this same product-coverage source rather than become a competing catalogue.

| Country / scope | Category | Financial products / investable assets | Current OMM capability (code review) | Proposed plan coverage / priority |
| --- | --- | --- | --- | --- |
| Malaysia | Bursa listed equities | Main, ACE, LEAP market common shares | **Implemented in code; rollout pending:** shared Bursa catalogue lookup, opening-balance and buy/sell ledger, dated FX snapshots, and member valuation history are supported. Apply pending migrations and complete browser verification before claiming deployed coverage. | **P1 — Implemented:** curated catalogue/import, common-share trades, dated FX, and user valuation history; verify rollout and data coverage. |
| Malaysia | Bursa listed securities | Warrants and structured warrants | **Implemented in code; rollout pending:** controlled warrant type and underlying/contract identification fields are available; no lifecycle automation. | **P1 — Basic identification and trade tracking only:** manually imported prices; no warrant valuation, exercise/settlement, expiry lifecycle, or automated event handling. |
| Malaysia | Bursa listed securities | Stapled securities (for example, KLCCP Stapled Security, 5235SS) | **Stapled identity is supported.** The verified local data contains two intentional constituent-name rows sharing `5235SS`; preserve their constituent relationship and do not treat them as ordinary duplicates or predecessor/successor versions. | **P1 — Basic identification and shared trade/value tracking:** preserve the component relationship; do not impose a simplistic market/symbol uniqueness rule. |
| Malaysia | Listed funds | Bursa-listed ETFs and M-REITs | **Implemented in code; rollout/data coverage pending:** listing-backed ETF/REIT lookup and shared trade history are supported; verify catalogue coverage by venue before claiming all listings are available. | **P1 — Implemented:** shared listing catalogue and trade flow for ETFs and REITs; verify rollout and data coverage. |
| Malaysia | Retirement | EPF/KWSP Accounts 1, 2, 3 | **Structured flow:** dedicated balances and contribution/dividend fields; user-entered. Shared profile-currency display conversion is implemented in code and depends on available dated FX data. | Keep existing flow; preserve native values and dated FX provenance. |
| Malaysia | Retirement / savings funds | PRS; Tabung Haji | **Partial/manual:** no dedicated PRS type; Tabung Haji is a hidden/stub type; generic fund or Others entry may be used. | Not a dedicated workstream in this plan; retain as visible roadmap gaps/manual entry until prioritized. |
| Malaysia | Unit trusts | ASNB fixed-price funds (ASB/ASM variants), other unit trusts | **Structured today:** ASB/ASM choices and generic unit-trust unit/NAV tracking; user-entered. | Keep existing flows; no comprehensive fund catalogue/import is proposed here. |
| Malaysia | Cash and deposits | Savings/current accounts, cash, foreign-currency holdings, fixed deposits | **Structured flow:** dedicated forms; fixed deposits capture principal, rate, tenure, and dates; FX holdings retain transactions and rates. Shared profile-currency display conversion is implemented in code; available dated FX coverage still depends on reference data. | Keep existing flows and shared dated-FX display; no bank feeds. |
| Malaysia | Cash management / fixed income | Money-market or cash-management funds, retail sukuk, government/corporate bonds | **Partial/manual:** some funds can use generic unit-trust fields; no dedicated bond/sukuk lifecycle or market catalogue. | Not in this plan’s detailed product logic; use manual entry until separately prioritized. |
| Malaysia | Real estate | Residential/commercial property, rental income | **Structured flow:** property details, valuation/cost, rent/cost fields, linked mortgage, and profile-currency display conversion are implemented in code. | Keep shared currency-display rules; no property price feed. |
| Malaysia | Precious metals | Physical gold/silver, jewellery/coins, digital gold accounts | **Structured flow:** weight/form and user-entered price/buyback values; shared currency-display conversion applies; no provider price integration. | Keep existing flow; no provider price integration. |
| Malaysia | Digital assets | Cryptocurrency | **Structured flow:** symbol, quantity, wallet/exchange, and user-entered prices; shared currency-display conversion applies; no exchange integration. | Keep existing flow; no exchange integration. |
| United States | Listed equities | NYSE, Nasdaq, NYSE American (AMEX alias), NYSE Arca common shares and ADRs | **Implemented in code; data coverage incomplete:** shared picker, listing-linked opening trades, fee snapshots, dated FX, and valuations are supported. The verified local seed has 38 Nasdaq and 85 NYSE listings; AMEX and NYSE Arca currently have none. Migrations and browser verification remain pending. | **P1 — Implemented for the agreed venues:** curated listings, shared picker, trades, fees, and dated FX; expand/verify listing coverage separately. |
| United States | Listed funds | US-listed ETFs and REITs | **Implemented in code; data coverage incomplete:** listing-backed ETF/REIT lookup and shared trade flow are supported; only seeded listings can currently be selected. Migrations and browser verification remain pending. | **P1 — Implemented:** shared listing catalogue and trade flow; expand/verify listing coverage separately. |
| United States | Listed securities | OTCQX, OTCQB, OTC Pink / other OTC listings | **Manual/limited today:** may be represented as a manually entered holding; not part of the initial shared catalogue. | **Out of initial catalogue scope:** manual fallback only; reassess by priority later. |
| United States | Retirement | 401(k), Traditional/Roth IRA, employer plans | **Manual only:** no dedicated US retirement account model or specialized form. | Outside this plan’s dedicated product scope; keep as a roadmap gap/manual entry. |
| United States | Cash and deposits | Bank savings, CDs, money-market deposit accounts | **Partial/manual:** general savings and fixed-deposit flows exist, without dedicated US institution/product coverage. Shared profile-currency display conversion applies to saved currencies when dated FX data is available. | No US bank integration or product catalogue in this plan. |
| United States | Fixed income | Treasury bills/notes/bonds, municipal and corporate bonds | **Manual only:** no dedicated bond holdings, coupon, maturity, or market-data workflow. | Outside this plan’s detailed product scope; roadmap candidate. |
| United States | Real estate | Residential/commercial property and rental income | **Structured flow:** generic property entry, dated member valuation history, and profile-currency display conversion are implemented in code; available FX data and pending migrations affect rollout. | Shared profile-currency and dated valuation rules; no property price feed. |
| United States | Metals and commodities | Physical gold/silver; commodity ETFs; commodity futures | **Partial:** metals and listed ETF holdings can use generic existing forms; no commodity futures workflow. | Listed ETFs are in the security scope; physical metals keep existing flow; futures remain out of scope. |
| United States | Digital assets | Cryptocurrency | **Structured flow:** generic crypto holding form, manually valued with shared profile-currency display conversion; not tied to a US exchange or quote feed. | Keep existing flow; no exchange integration. |
| Both / global | Other investments | Private equity, private funds, venture holdings, collectibles, cash-value insurance, annuities, and other non-catalogued investments | **Manual investment flow implemented in code:** member-owned positions support opening balances and buy/sell history with shared FX/fee snapshots and overall WAC P/L. No shared catalogue, Admin price feed, sector mapping, or realized/unrealized P/L split; migration rollout and browser review remain. | **P1 — Implemented:** basic manual positions and transaction history; specialized product fields and analytics remain out of scope. |
| Both / global | Liabilities | Mortgages, credit cards, vehicle, education and personal loans, tax payable, other debt | **Structured flow:** dedicated Burdens records retain native currency; shared profile-currency display conversion is implemented in code and depends on available dated FX data. | Profile-currency display is implemented; no lender connections. |
| Both / global | Income and expenses | Employment, mine-generated/passive and one-off income; recurring expenses | **Structured flow:** separate currency-aware income and expense records; mine-generated income can link to an asset. Shared profile-currency display conversion is implemented in code and depends on available dated FX data. | Profile-currency display is implemented; preserve native values and dated FX provenance. |

**Marketing guardrail:** Only describe an item as “covered” when it has a supported OMM flow at the level being claimed. Generic manual value entry is not equivalent to dedicated product tracking, integrated pricing, or transaction history. Confirm deployment/data availability separately before publishing market-coverage claims.

## 5. Goals

1. Admin can find, add, edit, deactivate, import, and classify Bursa and US securities through one multi-market catalogue.
2. Security currency is explicit and consistent with the selected market/listing, with sensible defaults and validation.
3. Admin can maintain curated securities, dated shared prices, fee defaults, FX rates, logos, and optional company websites without live feeds.
4. Members can record multiple Bursa and US buys/sells, backdate transactions and valuations, and correct entries without losing history.
5. Members can use the shared multi-market picker in the dividend calculator and holding entry; the calculator keeps its manual editing capability.
6. OMM displays current Mines, Loans, Property, Income, and Expenses in the profile reporting currency while retaining native amounts and dated FX provenance.
7. Admin can see data gaps that affect member holdings and CrystalBall, using existing mappings and services.
8. The same data and validation rules serve UI, import, and API entry points.

## 6. Non-goals

- Real-time quotes, automated market-data scraping, and CB-108.
- Automated FX feeds or automatic conversion based on an undisclosed rate.
- Enabling Singapore, Taiwan, or other markets in production; the model should be ready, but rollout is out of scope here.
- Adding OTC Markets to the initial US catalogue rollout; members still need a manual portfolio fallback for unsupported holdings.
- Trade execution, broker connectivity, or custody reconciliation.
- Rebuilding Public portfolio features or CrystalBall mapping tools that already exist.
- Creating a new API host or microservice before a concrete client/deployment need exists.

## 7. Delivery phases

### Phase 0 — Verify data and end-to-end behavior

**Outcome:** A verified baseline and a short list of required schema/UI changes.

- Check whether the US seed has been applied in staging and production; record actual Country, Exchange, Market, Sector, Stock, Currency, and CrystalBall mapping counts.
- Inventory venue values in the current Admin form, seed files, EF configuration, and target database. The corrected working-copy seed defines NYSE, Nasdaq, NYSE American/AMEX, and NYSE Arca; verify those rows after a separately reviewed rollout. OTC Markets are outside the initial catalogue scope.
- Record security types and country taxonomies, including Bursa warrant identification/contract terms. Verify that each US stock's Sector belongs to the country resolved through its Market → Exchange, and each assigned SubSector belongs to that exact Sector. The SQL seed comments say US listings reuse KLSE sector IDs (1, 4, 6, 10, 12, 13); inspect the target database and correct seed/import mappings to US-owned sector rows. Do not treat reused numeric IDs as a cross-country mapping.
- Inspect EF model configuration and actual database constraints for listing identity; report duplicates, renamed tickers, soft-deleted rows, ISINs, and multiple security types. Do not assume a unique index exists or prescribe one before this check.
- Report MinePosition.StockId linkage and text-only stock holding coverage; trace one Bursa and one US holding through Admin, the shared picker/dividend calculator, saved holding, transaction history, portfolio reporting, and CrystalBall.
- Inventory existing `Stock.CurrentPrice`, `MineMetadata.CurrentSharePrice`, profile currency, and all user-record currencies before defining conversions.
- Inventory available FX and trading-cost history. Use available dated rates/schedules as prefill defaults and allow members to enter actual historical FX and fees when reference data is absent. No full historical backfill is assumed in Phase 0.
- Check the AoT `wwwroot/img` deployment pattern against OMM's Render persistence setup before enabling runtime logo uploads. If durable runtime storage is unavailable, keep `/img/stocks/` references deployment-managed and do not enable uploads that can disappear on redeploy.
- Produce a data gap report before applying or reapplying any seed/import.

**Exit criteria:** Findings are written down; no duplicate catalogue or currency table is proposed; agreed venue rows and same-country sector/subsector ownership are verified; price as-of date and age display is specified; and any live data mutation is separately reviewed and uses an idempotent procedure.

### Phase 1 — Multi-market security catalogue

**Outcome:** A single Admin catalogue that can safely maintain Bursa and US listings.

- Rename the Admin experience to **Securities** or **Stocks & ETFs**, with country/exchange/market filters. Preserve `/admin/klse-stocks` as a compatible route if needed.
- Reorganize the Admin sidebar into clear groups: Overview; Market Data; CrystalBall setup; CrystalBall operations; Accounts; System. Put **Markets & Sectors before Securities** within Market Data, and place Company Exposure with CrystalBall setup. Preserve existing routes and authorization; keep the grouping usable in the collapsed/mobile sidebar.
- Maintain the product coverage catalogue in this plan as a country/category/product matrix with current status and roadmap disposition. Keep it distinct from database listing rows; do not treat an active Country/Exchange/Market row as proof that a product is fully supported.
- Reuse Country → Exchange → Market relationships for cascading filters and forms.
- Derive the initial listing currency from the selected market/exchange/country default; let Admin override only when valid and visibly intentional.
- Add an explicit security type using a controlled enum/reference list: equity/common stock, ADR, ETF, REIT, Bursa-listed warrant, and stapled security. For a stapled security such as 5235SS, store one tradable listing and describe its constituent relationship; do not create one listing per component. For warrants capture the underlying listing and key contract terms (expiry, exercise price, conversion ratio) for identification and basic trade tracking only; do not add warrant valuation, exercise/settlement, expiry lifecycle, or automated event handling.
- Keep stock code/listing symbol, issuer name, exchange-specific symbol, and existing identifiers clear in UI and search results.
- Use a stable listing identity based on MarketId/venue plus normalized symbol, with ISIN and other identifiers supporting review; security type is classification rather than a substitute for listing identity. Do not mutate a historical listing row to represent a successor listing after a version-defining identity change; create the successor as the sole active row and retain the predecessor as inactive, dated history with a change note and successor link. Correcting an erroneous value that did not reflect a real-world listing change should not create a new listing version.
- Show country, exchange, market, type, currency, sector/subsector, and active status in the result grid.
- Retain the existing Shariah field for records where it applies; do not use it as a proxy for security type or country.
- Add optional company website and JPG/PNG logo upload. Store a file reference under `/img/stocks/`; do not store image bytes in the stock row. Show them in shared member picker/dividend-calculator results if straightforward.
- Add searchable aliases to stock maintenance and the curated import template, with alias kind and optional language/source. In the member picker, return a single result per canonical security even when the query matches multiple aliases.
- Keep country-owned sectors and subsectors in the existing country-aware tables. Validate that a listing's sector country matches its market's exchange country and that its subsector belongs to its sector. Do not build a cross-country mapping table in this phase; revisit only for a concrete CrystalBall comparison feature.
- Add effective-dated shared price observations with source and as-of date for weekly/monthly Admin uploads. Treat the newest applicable observation as the Admin reference; always show its as-of date and age, without a stale warning threshold or label.

**Acceptance criteria:** Admin can maintain Bursa and US listings across the agreed venues/types; selecting a market gives the correct currency default; aliases resolve to one canonical security; the product coverage catalogue distinguishes current capability from planned scope; the sidebar groups and orders related pages clearly; logos/websites are optional; country taxonomy remains country-scoped without a crosswalk table; price imports preserve dated observations; existing Malaysian workflows continue to resolve the same stock records.

### Phase 2 — Curated bulk import and updates

**Outcome:** Lower-cost maintenance of a broader US list without live feeds or duplicated validation.

- Provide a documented CSV template for country, exchange, market, symbol, security type, issuer name, currency, sector/subsector, identifiers, aliases, active status, and optional dated price/fundamental fields. Warrant rows include underlying listing identity, expiry, exercise price, and conversion ratio.
- Support **Append**, **Upsert**, and **Full reconcile** modes, with a preview before applying changes.
- Show row-level validation and explicit insert/update/unchanged/deactivate/error counts.
- Use one shared import/validation service for CSV and any future API. Do not duplicate normalization or validation rules in the page.
- Match existing rows by StockId when available; match current listings by market/venue plus normalized symbol, with ISIN and other identifiers supporting resolution. For a confirmed version-defining listing change, insert the successor and deactivate/link the predecessor rather than overwriting its historical identity. Detect ambiguity and require review rather than silently merging records.
- Report invalid market/currency combinations, missing identifiers, duplicate symbols, invalid taxonomy IDs, and unsupported types.
- Record who imported, when, source/provider reference, as-of date, file hash/name, and import summary. Keep a downloadable error report and reversible batch history.
- Full reconcile previews records absent from the input and soft-deactivates them only after confirmation. Never hard-delete securities that portfolios or CrystalBall mappings reference.
- Keep the existing SQL seed as a bootstrap/reference artifact until Phase 0 confirms whether to retain, replace, or document it as one-time only.

**Acceptance criteria:** Reapplying the same curated input creates no duplicate active listings; absent rows are untouched in Append/Upsert and only deactivated in confirmed Full reconcile; confirmed listing changes retain a dated inactive predecessor and one active successor; invalid/ambiguous rows are visible before save; historical holdings and trades continue to resolve to the exact listing version they referenced.

### Phase 3 — Member multi-market selection, manual investments, FX snapshots, and holding integrity

**Outcome:** Members can record Malaysian and US stocks in one portfolio using authoritative security records.

- Generalize the existing shared stock lookup for all supported markets and reuse it in Mines and the dividend calculator. Do not build a second US picker. Decision Pathway is excluded from new integration work due to its planned retirement after CrystalBall is stable.
- Return and display symbol, issuer/security name, exchange, market, listing currency, type, and optional logo/website in picker results. The dividend calculator remains manual-editable and can operate for securities with or without dividends.
- Search aliases as part of the same shared lookup and collapse alias hits to one canonical listing. Show the matched alternate label as secondary context when useful.
- Support single-component and multi-component gross dividend inputs/events with one derived gross total per share. Persist each component's category, currency, effective/payment details, and source so a stapled security such as 5235SS can be represented without special-case columns.
- Store effective-dated dividend tax treatment rules and preserve actual user-reported withholding/net amounts and the applied rule snapshot where receipts are recorded. Do not assume tax residency from profile country/currency or calculate personal annual liability in this phase.
- Require StockId for new catalogue-linked stock transactions; existing text-only holdings remain readable and may be linked through a reviewed best-effort process.
- Let a member create a manual investment position for an unsupported/non-catalogued investment, with a name, category, optional symbol/venue, native currency, notes, and manually entered current value. Keep it member-owned and separate from the shared Stock catalogue.
- Add a `StockTrade` ledger for repeated and backdated buys/sells, plus an opening-balance entry for users adding a position they already own. Use decimal share quantities; enforce whole-share Bursa quantities at the application layer where applicable.
- Reuse one transaction ledger and shared validation, FX snapshot, fee snapshot, and voiding services for catalogue-linked securities and manual investment positions. The calculation service supports WAC/estimated realized gain for unitized catalogue trades and overall cash-flow P/L for manual positions; a transaction links to either a shared Stock or a member-owned manual position. Do not implement a second ledger or duplicate calculation path.
- Keep the manual transaction form short: buy/sell, date, currency, amount, and fees; capture quantity and unit price when the investment is unitized. Save the user's applied FX rate. A manual sell reduces the member's own position and never changes shared reference data.
- For manual investments, show overall P/L as current value plus sale proceeds minus purchase costs and fees. Do not label amounts as realized/unrealized; keep WAC realized-gain estimates for unitized catalogue trades.
- Add the effective-dated FX reference and per-trade FX snapshot support before or alongside trade entry. Save quote direction, currencies, applied rate, rate date, and source/manual status with each trade. A profile currency or future FX-table change must not mutate the trade.
- Save actual fee values and fee-entry mode/details on each trade from this phase. Support detailed fee entry or one total fee/all-in cost; Admin schedule prefill may be added later. Never recompute old trades from a changed default.
- Let users void mistaken trades while preserving the history row and audit details. Recalculate active quantity and weighted-average cost from non-voided trades; show estimated realized gain/loss, not tax-lot reporting.
- Reuse existing member-owned services, validation, and forms; do not create parallel US-stock-only portfolio CRUD.

**Acceptance criteria:** A member can record multiple Bursa/US catalogue trades and manual-investment buys/sells, including backdated activity; catalogue entries link to StockId and manual entries to a member-owned position; saved rates/fees and void history are preserved; WAC-based results recalculate from active unitized trades; manual positions contribute to portfolio totals without becoming shared securities; the shared picker resolves aliases once; component-based distributions retain their gross/tax classifications and historical applied treatment without hardcoded tax rates.

### Phase 4 — Currency and valuation clarity

**Outcome:** Members and CrystalBall can distinguish instrument value from base-currency portfolio value.

- Keep the existing Currency master. Profile currency is the primary display/reporting currency and a form default when no record-specific currency exists; stock trade currency comes from the selected listing. Profile country is a default/context, not a replacement for listing country.
- Maintain the generic Admin-managed, effective-dated FX table introduced as a trade-entry dependency in Phase 3. Use one documented quote direction, source, rate date, entry audit, and history. Initial data should cover relevant MYR/USD use; other active currency pairs are supported as rates are entered.
- Use the FX table to prefill forms by transaction/valuation date. Let members edit the applied rate. Save applied rate, source/manual status, source and target currencies, rate date, and converted amount on each dated transaction/financial event so later table edits do not alter history.
- Convert current Mines, Loans, Property, Income, Expenses, and securities into profile reporting currency for primary display. Retain native amount/currency and show it on details; changing profile currency changes the displayed conversion only.
- For historical trades and cashflows use their saved event-date rate for the historical equivalent. For current market values and outstanding balances use the applicable valuation-date rate. Keep purchase cost/FX separate from current value/FX.
- Where rates are unavailable, retain and show the native amount with conversion unavailable; never silently substitute today's rate for a historical event.
- Store Admin's shared `StockPriceObservation` rows separately from member-specific dated holding valuations. A member may add/edit/backdate their own price record; it never changes the Admin price and remains active until reset to the shared reference. Show price source and as-of date, and allow a valuation record to be voided/corrected with history preserved. Price history is not a prerequisite for trade entry.
- For legacy user-entered stocks, offer Admin's shared reference as a default; members can edit their own current valuation. Keep weekly/monthly price data visibly dated and show its age without a stale warning threshold or label; live quote integration remains deferred.
- Route FX calculations through one shared conversion service for all modules and CrystalBall. Dashboard, holding details, recurring amounts, and historical views must use consistent date rules.

**Acceptance criteria:** The UI uses the selected profile currency for converted displays, preserves native amounts, and shows the rate/date used; changing profile currency or an Admin rate never changes a saved transaction; member valuation overrides do not affect other users; missing FX is explicit.

### Phase 5 — Admin trading-cost schedules and review tools

**Outcome:** Admin defaults make trade entry easier without making broker-dependent or historical fees look authoritative.

- Add effective-dated fee schedules by country/market and security type as optional prefill defaults, with fee label, calculation method (percentage, fixed, per-unit), minimum, cap, side applicability, and rounding rule as applicable. Actual fee snapshots are already stored by Phase 3.
- Keep brokerage as an editable estimate because it may depend on a member's broker/plan. Provide space for market/regulatory fee components and user-entered fees.
- Implement the shared calculator from declarative rules (trade-value percentage, per-unit, fixed amount; buy/sell/both; minimum, cap, and rounding). It must not contain Bursa- or US-only branching. Bursa and US templates, broker profiles, and future market rules are data consumed by that calculator.
- Admin maintains two related records: a market/regulatory template (for example, Bursa clearing/stamp/SST or US SEC/TAF) and an optional broker/platform plan. Each broker plan explicitly marks a market charge as pass-through, absorbed, or custom; it never silently assumes that every broker bills every regulatory charge.
- After a catalogue security is selected, render the shared member trade form with a contextual cost panel. Bursa shows only MYR/Bursa labels; US shows only USD/US labels. Keep the generic shared details (side, date, quantity, native price, broker/profile, FX snapshot) common. The member can reveal an advanced “Match my contract note” panel to edit line items or enter one total.
- Prefill the schedule valid on the trade date when one exists. For historical dates with no configured schedule, leave values blank or label any selected default clearly; never silently apply today's fees to an old trade.
- Let a member choose detailed breakdown or one total fee/all-in acquisition cost, change any rate/amount, and save the actual choice with the transaction.
- Treat Admin fee schedule updates as prospective defaults. Existing trades retain the actual fee and rate snapshots saved at entry.
- Extend the existing coverage area with rate-pair coverage, shared-price as-of date/age, active fee schedules, incomplete securities, and CrystalBall mapping coverage.
- Keep member-level trade/valuation detail private; Admin views should show aggregate coverage unless explicit audited support access is needed.

**Acceptance criteria:** Current Bursa/US forms prefill configured defaults; historical trades can use custom fees or a lump sum; changing an Admin schedule does not alter any saved trade; missing schedules and FX pairs are visible.

### Phase 6 — Admin data coverage and review tools

**Outcome:** Admin can identify and fix catalog gaps before they produce confusing member or CrystalBall results.

- Add a coverage summary to the existing master-data/CrystalBall Admin area for active securities by country, exchange, market, security type, currency, sector/subsector, shared-price as-of date/age, FX-pair coverage, fee schedule, and mapping status.
- Keep any future Admin-facing support summary distinct from operational data-quality counts and render the canonical product coverage catalogue rather than duplicating its status/priority data in a new master table.
- Filter to unmapped/incomplete securities and link to existing edit/mapping flows.
- Distinguish official/listing sector classification from scenario-theme/company exposure mappings.
- Report inactive listings still referenced by holdings, trades, or recent CrystalBall analyses.
- Add data-quality checks for duplicate listing identities, unsupported currency, invalid parent relationships, missing shared prices, and missing FX or fee data; show data ages without stale labels.
- Keep reporting aggregate by default; do not expose member portfolio details unnecessarily in the Admin catalogue.

**Acceptance criteria:** Admin can find active securities missing required taxonomy/mappings and review dated reference data, then navigate to existing maintenance paths; summary counts agree with detail queries.

## 8. Shared implementation boundaries (DRY)

- **Master data and migrations:** Public's `ApplicationDbContext` owns all additive migrations for shared and member data in the `public` schema. This includes Country, Exchange, Market, Sector, SubSector, Stock, `StockPriceObservation`, FX rate records, fee-schedule/reference records, `StockTrade`, member-owned manual investment positions/transactions, and per-holding dated valuations. Admin maps/manages shared reference tables and must not introduce a competing migration stream.
- **Currency:** Extend and use the existing Currency master. Do not add market-specific currency lookup tables.
- **Business rules:** Put reusable validation, normalization, import, lookup, and coverage operations behind shared services/contracts according to `AGENTS.md`. Keep Admin identity/audit authorization in Admin.
- **User interface:** Admin pages become consumers of those services. Public selection uses the same lookup rules and master records.
- **APIs:** Add endpoints only for concrete client/integration needs, and have them call the same application service used by the UI. Do not create API-only business logic.
- **Schema:** Implement approved schema changes through EF CLI additive migrations generated by `OMM.Public`; do not hand-author migrations or edit applied migrations.

## 9. Proposed work items

| ID | Work item | Phase | Priority | Depends on | Status |
| --- | --- | --- | --- | --- | --- |
| AMM-001 | Verify US seed and cross-project MY/US holding path | 0 | P0 | None | Local seed applied and verified on 2026-12-04 through the Public user-secret connection: 2 countries, 2 exchanges, 7 markets, 26 sectors, 83 subsectors, 1,182 stocks, and 190 active CrystalBall stock mappings; US has 38 Nasdaq and 85 NYSE listings, while AMEX/NYSE Arca currently have no listings; the repeated 5235SS rows are intentional constituent-name representations of one stapled security; end-to-end holding/browser verification remains |
| AMM-002 | Document instrument/listing identity, version history, and supported types | 0 | P0 | AMM-001 | 5235SS confirmed as a stapled security whose constituent names share one tradable symbol; AMM-004 adopts the Section 11 identity boundary and correction-vs-version workflow; do not soft-deactivate the intentional constituent rows or add a simplistic market/symbol uniqueness constraint |
| AMM-003 | Admin multi-market catalogue work package; assign the child slices below | 1 | P1 | AMM-001 | In progress |
| AMM-003a | Generalize catalogue naming, Country → Exchange → Market filters, listing-currency display, and country-scoped sector UI/server validation (`KlseStocks.razor`, `StockEditModal.razor`, `SecurityClassificationValidator.cs`) | 1 | P1 | None | Implemented; Admin build passed; browser review pending |
| AMM-003b | Finalize market-dependent add/edit defaults and validation after Phase 0 confirms target reference data | 1 | P1 | AMM-001, AMM-003a | Implemented; Public/Admin builds pass; US behavior awaits seed rollout and UI review |
| AMM-004 | Add security type, listing-version history, and identity validation if Phase 0 confirms gaps | 1 | P1 | AMM-002 | Implemented; controlled security types, warrant identification fields, dated predecessor/successor links, explicit correction notes, and Admin validation; migration `20261204012434_AddStockSecurityTypesAndListingVersions` generated/not applied; Admin, Public, and Integration.Tests builds pass, tests not run; simplistic unique index remains deferred because 5235SS intentionally has constituent-name rows |
| AMM-005 | Build reviewed idempotent curated import workflow with explicit successor/deactivation handling | 2 | P1 | AMM-003b, AMM-004 | Implemented; Admin CSV template and preview/apply flows support Append, Upsert, and market-scoped confirmed Full reconcile, explicit successor rows, audit/hash history, and snapshot-guarded reversal; migration `20261204020719_AddStockCatalogImportHistory` generated/not applied; dated price/fundamental imports deferred to AMM-009; Admin, Public, and Integration.Tests builds pass, tests not run |
| AMM-006 | Generalize member lookup and persist authoritative instrument link | 3 | P1 | AMM-001, AMM-003b | Implemented; Add Mine validates and persists the catalogue StockId and creates the matching opening-balance ledger trade atomically; Public and Integration.Tests builds pass, tests not run |
| AMM-007 | Add `StockTrade` history, decimal quantities, actual fee snapshots, WAC, estimated realized gain/loss, and soft-void history | 3 | P1 | AMM-001, AMM-002, AMM-008a | Implemented; shared/Public trade ledger supports decimal quantities, immutable fee/FX snapshots, WAC and estimated realized P/L, replacement/void history, and manual positions; migration `20261203032244_AddStockTradeLedgerAndSnapshots` generated/not applied; Public and Integration.Tests builds pass, tests not run |
| AMM-008a | Add effective-dated FX reference and editable per-trade FX snapshots required for trade entry | 3 | P1 | AMM-001 | Implemented; Admin FX maintenance, shared direct/inverse date resolver, and trade-form prefill/override are wired; migration `20261203151918_AddEffectiveDatedFxRates` generated and not applied; build passed, tests not run |
| AMM-008b | Convert portfolio displays into profile currency through shared dated-FX rules | 4 | P1 | AMM-008a | Implemented; Mines, Burdens, Income, Expenses, and dashboard use shared dated FX conversion with native values and rate provenance; quote lookups cached per UI scope; Public build passed, tests not run |
| AMM-009 | Add shared Admin price observations and per-holding backdated valuation overrides | 4 | P1 | AMM-001, AMM-006 | Implemented; Admin dated-price CSV import and shared observations, member valuation history with backdate/correct/void/reset, and portfolio/dashboard valuation resolution are wired; Add Mine records an optional initial price as a dated member event; migrations `20261204043102_AddStockPriceObservations` and `20261204050624_AddStockHoldingValuations` generated/not applied; Admin, Public, and Integration.Tests builds pass, tests not run; local rollout and browser QA pending |
| AMM-010 | Add reusable multi-market picker for holdings and dividend calculator with alias resolution | 3 | P1 | AMM-003b, AMM-017 | Implemented; shared picker searches active multi-market listings and aliases, with country scoping for Add Mine; Public and Integration.Tests builds pass, tests not run |
| AMM-011 | Add effective-dated Admin fee defaults to prefill trade forms | 5 | P1 | AMM-007 | Implemented; member trade form can select eligible Admin broker plans and required routes for the selected security/date, while estimates use the listing's security type and preserve market-only/manual fee entry; selected profile is recorded with the trade and fee-line snapshots retain applicable rule/route provenance; Public and Admin builds pass; tests not run; AMM-011a migration remains unapplied and browser review is pending |
| AMM-011a | Add shared rule-driven trade-cost calculator and market-adaptive member cost-panel contract; no hard-coded Malaysia/US page logic | 3–5 | P1 | AMM-007, AMM-008a | Implemented; shared rule-driven calculator, effective-dated market/broker schedules, Admin template/profile maintenance, member estimate/adjusted/manual fee modes, immutable fee-line snapshots, and explicit estimate-failure fallback are wired; migration `20261203080043_AddTradeFeeSchedulesAndBrokerPlans` generated/not applied; Admin/Public and Integration.Tests builds pass, tests not run; browser review pending |
| AMM-012 | Add JPG/PNG stock-logo upload and optional website metadata | 1 | P2 | AMM-003b | Implemented; Admin supports validated JPEG/PNG uploads (512 KB maximum), removal, preview, and optional HTTP(S) company website; logos are stored in the shared PostgreSQL master-data database and served through `/img/stocks/{stockId}`; Public lookup includes logo/website context; migration `20261204073214_StockLogoAndWebsiteMetadata` generated/not applied; Admin, Public, and Integration.Tests builds pass, tests not run; browser QA pending |
| AMM-013 | Add market/FX/price/fee/CrystalBall coverage view to existing Admin tools | 6 | P1 | AMM-003b, AMM-008b, AMM-009, AMM-011 | Implemented; added `/admin/market-coverage` aggregate view with market listings, dated/current price coverage, effective FX pairs, fee rules, broker plans, and CrystalBall mapping readiness; Admin build passes; browser review pending |
| AMM-014 | Maintain the product coverage catalogue for roadmap/marketing; reuse its source if an Admin view is needed | 0 | P1 | AMM-001, AMM-002 | Implemented; Section 4 reconciled with current code capabilities, verified local US listing counts, known migration/deployment gates, and remaining product-data gaps; keep it updated as roadmap work completes |
| AMM-015 | Add member-owned manual investment positions and buy/sell history using shared transaction, FX, fee, and P/L rules | 3 | P1 | AMM-007, AMM-008a | Implemented; `Others` mines now use the shared immutable trade ledger for named manual positions with buy/sell/opening-balance entries, shared fee/FX snapshots, WAC, and P/L; Public build passes; browser review pending |
| AMM-016 | Reorganize Admin sidebar groups and order Markets & Sectors before Securities (`OMM.Admin/Components/Layout/AdminLayout.razor`) | 1 | P2 | None | Implemented; Admin build passed; browser review pending |
| AMM-017 | Add normalized `StockAlias` master data, Admin/import maintenance, and canonical grouped search | 1–3 | P1 | AMM-003b | In progress: shared entity, Admin editing, and Public lookup integration implemented; migration generated/not applied; bulk import maintenance and UI review remain |
| AMM-018 | Add component-based dividend events and effective-dated tax-treatment snapshots; keep tax liability calculation separate | 3 | P1 | AMM-010, AMM-017 | In progress: shared event/component/treatment entities, Public calculator breakdown, member receipt capture/history, Admin rule maintenance, and effective-rule selection for single- and multi-component receipts implemented; migrations generated/not applied; browser review remains |

Priorities and IDs are draft placeholders. Status is the shared execution tracker; update it with each agent handoff. No implementation estimate is assigned until Phase 0 has confirmed the actual environment state and data gaps.

## 10. Agent handoff and parallel execution

This plan is intended to be handed to Codex, Copilot, or another coding agent without relying on the original conversation. The receiving agent must read this plan and the repository's `AGENTS.md`; the plan's agreed decisions and scope are the product brief.

- Assign work by **AMM ID**. Include the task's phase, dependencies, acceptance criteria, relevant source paths, and allowed scope in the agent prompt. Do not assign work whose dependencies are unfinished.
- Treat Section 2 as the accepted product decisions and Section 4 as the current-vs-target product coverage record. Do not reopen settled decisions (venues, age-only price display, basic warrant tracking, manual investment buy/sell history, or overall manual P/L) unless repository evidence reveals a concrete contradiction.
- If code, seed data, or deployment state conflicts with the plan, report the evidence and impact before changing the approved scope. Phase 0 findings may refine implementation; they do not silently authorize production data writes.
- Keep parallel tasks on separate worktrees/branches and avoid assigning the same files or schema area to multiple agents. Only one assigned owner should generate a Public EF migration at a time. Public owns shared/member data migrations; Admin does not create a competing migration stream.
- Prefer independent slices (for example, sidebar UX and read-only catalog UI) for parallel work. Run dependent schema, import, transaction, and UI tasks sequentially or agree on contracts first. One integrator reviews DRY boundaries and merges the slices.
- Each agent's handoff must state: AMM ID completed; files changed; migration ID if any; assumptions or deviations; checks/builds/tests actually run; and remaining work. Follow `AGENTS.md` testing and migration rules.

Suggested agent prompt:

> Read `AGENTS.md` and `docs/admin-multi-market-enhancement-plan-draft-v1.md` fully. Implement only AMM-___ and its listed acceptance criteria. Respect the dependencies and decisions in Sections 2, 4, 7, 8, and 10. Inspect the current code before editing; reuse existing entities and shared services; do not duplicate business logic or alter settled product scope. Do not apply seed changes to production. Report files changed, migrations, actual verification performed, assumptions, and remaining work. If a real contradiction or unresolved product choice blocks this work item, explain the evidence and stop only that dependent slice.

## 11. Phase 0 verification and implementation assumptions

- Inspect EF configuration and actual database constraints and duplicates for listing identity; propose unique constraints only after evidence.
- AMM-004 adopts the version boundary: symbol, issuer/legal name, venue/market, security type, identifiers, and warrant underlying/contract terms are version-defining; an Admin must provide an explicit note to correct erroneous identity data in place. A successor becomes the active row, while its predecessor is retained inactive with an effective date, reason, and successor link. Treat the two `5235SS` rows as intentional constituent-name representations of one stapled security, not predecessor/successor versions or an ordinary duplicate. Preserve the relationship and do not add a simplistic unique database index on market and symbol.
- Confirm available historical FX/fee data. Use available rates/schedules as prefill defaults and allow user-entered actual historic values when data is absent; do not assume a full historical backfill.
- Verify OMM Render filesystem persistence against the AoT deployment pattern before enabling logo uploads.
- Compare Admin and Public master-data mappings where relevant; Public migrations remain the only migration stream for shared tables.
- Broker-specific fee profiles are maintained in Admin and selected by members only when active for the security, currency, and trade date. Without an applicable plan, market defaults or manual actual fee entry remain available; do not invent broker defaults.

## 12. Rollout approach

1. Verify staging data and run read-only gap reports.
2. Apply the agreed US venue scope and show shared-price as-of date/age without stale labels; verify listing identity, taxonomy, trade, fee, valuation, and FX assumptions.
3. Implement the Admin catalogue and curated import path. Build FX snapshots before or alongside trade entry; actual trade fees are saved from the first trade-ledger release. Admin fee defaults and dated shared prices may follow trade entry.
4. Verify shared picker/dividend calculator, member trade history, personal valuation overrides, and profile-currency display for Bursa and US holdings.
5. Review CrystalBall retrieval coverage for mapped/unmapped securities and show the applicable price as-of date/age; keep missing data explicit. Cross-country sector comparison mappings remain deferred unless a concrete CrystalBall requirement arises.
6. Roll out curated data in a reviewed batch and retain a rollback/export path.

Do not apply seed/import changes to production until the target data state, duplicate behavior, and rollback procedure have been reviewed.
