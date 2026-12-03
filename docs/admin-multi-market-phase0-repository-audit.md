# Admin Multi-Market Phase 0 — Repository Audit

**Date:** 2026-12-01  
**Status:** Repository-source review plus read-only query of local `neondb_local`. The user confirms production is 100% the same as this local database; production was not queried independently. Corrected US seed source is in the working copy and has not been applied.  
**Plan:** [Admin Multi-Market Enhancement Plan](admin-multi-market-enhancement-plan-draft-v1.md)

## Findings

### 0. Local database snapshot

Read-only queries against local `neondb_local` on 2026-12-01 found:

| Data | Local result |
| --- | --- |
| Countries / exchanges / markets | Malaysia only: 1 country, 1 Bursa exchange, and 3 markets (MAIN, ACE, LEAP). No US country, exchange, or market rows. |
| Currency master | 4 rows: MYR, SGD, USD, and EUR. The USD currency row exists independently of a US country/market. |
| Sectors / subsectors | 13 Malaysia-owned sectors and 47 subsectors; no US taxonomy rows. |
| Securities | 1,060 rows total; 1,059 active and not deleted. Active rows are 1,050 MAIN, 5 ACE, and 4 LEAP. |
| CrystalBall stock-sector mappings | Table exists; 0 rows. |
| Member holdings | 10 non-deleted Mine rows, all MYR. None has `Mine.Type` Stocks (`2`) or StocksUs (`13`). `MinePosition` has 0 rows and 0 StockId links. |
| History tables | No dedicated stock-trade, FX-rate, fee-schedule, or dated stock-price-observation table was found. |

The local database does not contain the US seed, so it cannot confirm how the seed's US sector assignments behave after application. The user confirms production has the same current state as this local database.

### 1. US seed and country-owned sector trees

- The EF `HasData` baseline in `OMM.Public/Data/ApplicationDbContext.cs` seeds Malaysia (`CountryId = 1`) and Malaysia-owned sectors. It does not seed the US country/exchange/market rows.
- The local database has no US reference rows; the user confirms production matches this state. The corrected working-copy SQL seed adds the US country (`Id = 2`), the grouped US exchange (`Id = 2`), and all four agreed market rows: NYSE (`4`), Nasdaq (`5`), NYSE American/AMEX (`6`), and NYSE Arca (`7`). It has not been applied.
- The earlier seed draft reused Malaysian sector IDs `1, 4, 6, 10, 12, 13` and associated subsectors for US securities. The corrected working-copy seed adds US-owned counterparts (`SectorId` `21..26`), places all US listing classifications under US-owned sectors/subsectors (`14..26`, `48..83`), and leaves broad/sector ETFs unclassified at company-sector level. No `SectorCrosswalk` is added.

### 2. Listing identity and constraints

- The `Stock` EF configuration maps required `StockCode`, `MarketId`, identifiers, and sector references, but defines no unique index for `(MarketId, normalized StockCode)`, ISIN, or another listing identity.
- The model snapshot has ordinary indexes for `MarketId`, `SectorId`, and `SubSectorId`. This establishes the repository model only; it does not establish the constraints or duplicates in staging or production.
- The Admin form blocks adding/moving a listing onto an occupied market/symbol pair while allowing edits that preserve an existing row's identity. A database uniqueness rule remains unresolved because the local catalog contains the duplicate below.
- Local data contains two active, non-deleted MAIN rows with symbol `5235SS`: ID 476 `KLCC PROPERTY HOLDINGS BERHAD` and ID 477 `KLCC REAL ESTATE INVESTMENT TRUST`. Both have blank ISINs. The source JSON contained both constituent names, which led OMM to model one tradable stapled security as two stock rows. The user selected the KLCC Property Holdings row as canonical. The JSON now keeps one row; database row 477 remains untouched and should be soft-deactivated through a separately reviewed data correction. Do not add a unique index until that cleanup is reviewed.
- `5235SS` is the KLCCP Stapled Security: one ordinary KLCC Property Holdings share stapled to one KLCC REIT unit. It is not simply an old company name; the former KLCCP ordinary-share listing was replaced by the stapled instrument. The supported security-type list should include `Stapled Security`.
- The shared `Currency` entity has been moved to `OMM.Shared` and mapped by both Public and Admin. The Admin listing form now reads active currencies from that existing table, defaults from the selected market country's configured currency, and validates the chosen code against the same master.

Evidence for the listing interpretation: [KLCCP Stapled Group’s official history](https://klcc.com.my/who-we-are/) identifies the combined group and stock code `5235SS`; its [annual report](https://klcc.com.my/iar/2019/image/download/KLCCP_IAR2019_Audited_Financial_Statement_of_KLCCP_and_KLCC_REIT.pdf) defines one stapled security as one KLCCP ordinary share plus one KLCC REIT unit. Bursa’s [company list](https://www.bursamalaysia.com/sites/5d809dcf39fba22790cad230/assets/6789be8bcd34aabd726ddde7/List_of_Companies.pdf) lists both constituent company names with `5235SS`, explaining why a company directory can produce two names for one tradable listing.

### 3. Member stock selection and persistence

- `IKlseStockLookupService` reads all active, non-deleted stock rows from the shared `Stock` table when its provider is `Database`, but its picker-facing result exposes only ID, code, and name. The optional JSON provider reads the KLSE-specific `wwwroot/data/klse-stocks.json` file.
- `StockSearchPicker` is used by the Malaysian stock/REIT/ETF holding form and dividend-calculator screens. The Malaysian form labels the exchange as Bursa Malaysia. `MineType.StocksUs` remains a separate manual ticker/exchange form with NASDAQ, NYSE, and AMEX choices; it does not select a shared catalogue record and omits NYSE Arca.
- `MinePositionEntity` has a nullable `StockId` foreign key, but the inspected primary stock holding form saves symbol/name metadata rather than assigning that key. The existing relationship therefore does not prove an authoritative listing link for current holdings.
- The repository cannot establish whether any deployed member records already carry stock links or whether the US SQL seed has been applied.

## Checks before applying the seed

The user confirms production matches local `neondb_local`. Treat the local snapshot above as the current production baseline for planning, but note that production was not queried independently. Before any later seed/import is applied, verify the target has not changed and review the deployment target explicitly. The current baseline requires:

1. Counts and IDs for Country, Exchange, Market, Sector, SubSector, Stock, Currency, and CrystalBall stock mappings.
2. The actual owner country for every sector/subsector referenced by US stock rows; identify rows that point to Malaysia-owned trees.
3. Presence and configuration of NYSE American and NYSE Arca rows, including their current exchange/market representation.
4. Existing constraints and duplicate/soft-deleted listing symbols by market, including ISIN and ticker-change cases.
5. Existing `MinePosition.StockId` usage and the distribution of catalog-linked versus text-only stock holdings.
6. Whether the SQL seed ran in the selected target and any ID collisions or partial application. The user-confirmed baseline has no US seed rows.

No production write, seed replay, or destructive cleanup is authorized by this audit. Use a reviewed idempotent correction after the live state is known.

## Implementation consequence

The country-scoped Admin editing slice is implemented and builds, but seed corrections and member-picker integration should wait until these data checks are complete. The next implementation slice can proceed against the existing shared catalog only after Phase 0 confirms the live rows and duplicate-resolution policy.
