# Crystal Ball v2.6 — Task Tracker

> **Source of truth:** [`docs/CrystalBall-Implementation-Plan-v2.6.md`](./CrystalBall-Implementation-Plan-v2.6.md)
> **Last updated:** 2026-11-29
> **Overall status:** Member UI, company exposure mapping, incident management, observability, golden question corpus, feature-switch rollback preparation, admin AI attempt logs, provider abstraction/integration, and portfolio snapshot traceability complete — 40 / 57 tracker tasks marked Done. Product owner has directed member availability and near-term production publication with initial per-member quotas of 5 successful analyses/day and 20/month; CB-402/403 reviews remain open, not approved.

---

## How to use this tracker

| Column | Meaning |
|---|---|
| **Status** | `Not started` / `In progress` / `Blocked` / `Done` / `Skipped` |
| **Priority** | `P0` = launch blocker · `P1` = important, not day-1 blocking |
| **Est.** | Rough effort in developer-days |
| **Depends on** | Must be complete before this ticket starts |
| **Assignee** | Who is working on it (agent ID, person, or `—`) |
| **Notes** | Brief progress note or blocker description |

**Statuses to use when handing off to another agent:**
- Set **Status** to `In progress` and **Assignee** to the agent conversation ID.
- When blocked, describe the blocker in **Notes** and set **Status** to `Blocked`.
- When done, set **Status** to `Done` and add a one-line note of what was actually created/changed.

---

## Summary dashboard

| Phase | Tickets | Done | In Progress | Blocked | Not Started | Skipped |
|---|---|---|---|---|---|---|
| Phase 0 — Foundations (CB-000–CB-010) | 11 | 2 | 0 | 0 | 9 | 0 |
| Phase 1 — Core MVP (CB-100–CB-116) | 17 | 16 | 0 | 0 | 0 | 1 |
| Phase 2 — Portfolio Intelligence (CB-200–CB-208) | 9 | 9 | 0 | 0 | 0 | 0 |
| Phase 3 — Reliability & Scale (CB-300–CB-310) | 11 | 10 | 0 | 0 | 1 | 0 |
| Phase 4 — Quality & Launch (CB-400–CB-408) | 9 | 3 | 1 | 2 | 3 | 0 |
| **Total** | **57** | **40** | **1** | **2** | **13** | **1** |

---

## Milestones

| Milestone | Description | Tickets | Status |
|---|---|---|---|
| **M1 — Foundations Complete** | Product, data, compliance, architecture, and provider decisions are approved | CB-000 to CB-010 | Not started |
| **M2 — Core MVP Complete** | Member can submit a question and receive a structured Crystal Ball analysis | CB-100 to CB-116 | Not started |
| **M3 — Portfolio Intelligence Complete** | Crystal Ball calculates and displays personalised portfolio exposure and recommendations | CB-200 to CB-208 | Not started |
| **M4 — Production Ready** | Reliability, caching, cost controls, admin observability, and failure handling are complete | CB-300 to CB-310 | Not started |
| **M5 — Launch Ready** | Quality, compliance, pilot, deployment, and rollout are complete | CB-400 to CB-408 | Not started |

---

## Sprint plan

| Sprint | Focus | Tickets |
|---|---|---|
| Sprint 1 | Foundations and core architecture | CB-000 to CB-009, CB-100 to CB-102 |
| Sprint 2 | AI Call 1, retrieval, and Gemini integration | CB-103 to CB-108 |
| Sprint 3 | AI Call 2, validation, API, and basic frontend | CB-109 to CB-115 |
| Sprint 4 | Portfolio intelligence | CB-200 to CB-208 |
| Sprint 5 | Reliability, caching, cost controls, and admin | CB-300 to CB-310 |
| Sprint 6 | Quality, compliance, pilot, and launch | CB-400 to CB-408 |

---

## Phase 0 — Foundations

> **Goal (M1):** All product, data, compliance, architecture, and provider decisions approved before any coding starts.
> **CB-007 decision (2026-11-25):** **Option A chosen** — use OMM admin-managed master data + one-time PostgreSQL seed (`docs/seed_crystal_ball_master_data.pgsql`) for KLSE + US stocks. External real-time finance API (`CB-108`) is deferred to v2 (no longer a Phase 1 blocker).

| Ticket | Area | Title | Description | Acceptance Criteria | Depends On | Priority | Est. | Status | Assignee | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| **CB-000** | Product | Product scope sign-off | Confirm Crystal Ball scope, member-only access, one deep-analysis mode, non-goals, and advisory boundary | Product owner approves scope; no direct buy/sell commands in v1 | — | P0 | 2d | Not started | — | — |
| **CB-001** | Product | Define badges, recommendation actions, and non-goals | Finalise claim-status badges, analysis badges, recommendation actions, evidence rules, and rumour handling | Badge taxonomy and recommendation enum approved | CB-000 | P0 | 2d | Not started | — | — |
| **CB-002** | Architecture | Confirm OMM architecture | Review backend, frontend, database, deployment, queue/background-job, and observability stack | Architecture decision record approved | — | P0 | 2d | Not started | — | — |
| **CB-003** | Data | Confirm portfolio and financial data schema | Review member, holdings, asset values, loans, income, property, cash, sector, and subsector tables | Data owner confirms available fields, ownership rules, and data quality | CB-002 | P0 | 3d | Not started | — | — |
| **CB-004** | Data | Confirm KLSE & US sector taxonomy | Review existing `Sector`/`SubSector`/`Stock` master tables and seed US-to-OMM sector/subsector mappings for full KLSE + US parity from Day 1 | Every Bursa and US holding can be mapped to a sector; unmapped holdings have a defined fallback | CB-003 | P0 | 3d | Not started | — | — |
| **CB-005** | Compliance | Define advisory scope | Determine whether Crystal Ball provides general scenario analysis or regulated personalised investment advice | Legal/compliance sign-off on permitted recommendations and disclaimers | CB-000 | P0 | 3d | Not started | — | — |
| **CB-006** | Security | Define privacy, retention, and access policy | Define PII minimisation, member isolation, log retention, source-link policy, and admin access | Security and privacy policy approved | CB-002 | P0 | 2d | Not started | — | — |
| **CB-007** | Integration | **External data strategy (resolved: Option A)** | Use OMM admin-managed master data + one-time PostgreSQL seed (`docs/seed_crystal_ball_master_data.pgsql`) for KLSE & US stocks; external real-time finance API deferred to v2. | Seed SQL ready; Admin manages updates | CB-002 | P0 | 3d | Done | — | Resolved 2026-11-25: Option A (Admin master data, no external API in v1) |
| **CB-008** | AI | Select AI provider and models | Confirm Gemini as initial provider; define model routing, fallback chain, and quality expectations | Provider abstraction requirement approved; no Gemini-specific logic outside provider layer | CB-002 | P0 | 2d | Not started | — | Gemini already chosen; model routing config to be finalised |
| **CB-009** | Delivery | Define MVP launch scope | Agree Phase 1–4 deliverables, launch gates, pilot group, and rollback plan | MVP definition and launch gates approved | CB-000, CB-005 | P0 | 2d | Not started | — | — |
| **CB-010** | Backend | **Clean-rewrite baseline** | Delete all superseded Phase 5 Crystal Ball files. Rewrite `IAiProvider`/`AiCompletionRequest`/`AiCompletionResult`, `GeminiAiProvider`, `CrystalBall.razor`, `Admin/Simulator.razor`, and `DecisionSupportServiceCollectionExtensions.cs`. See files list below. | Build compiles with zero Phase5 CB references; all DecisionPathway features still work | CB-002 | P0 | 3d | Done | — | Completed 2026-11-25: 6 superseded files deleted, `OMM.Shared/CrystalBall/` created. Admin simulator now runs Calls 1–2 against OMM taxonomy and optionally Call 3 against a synthetic-only holding; no member data or analysis records are used. Admin build passes. |

### CB-010 — Detailed file list

**Delete (Phase 5 Crystal Ball — superseded):**
- `OMM.Shared/DecisionSupport/AiProviderContracts.cs`
- `OMM.Shared/DecisionSupport/GoogleAiProvider.cs`
- `OMM.Shared/DecisionSupport/GoogleAiOptions.cs`
- `OMM.Shared/DecisionSupport/Phase5InquiryClassifier.cs`
- `OMM.Shared/DecisionSupport/Phase5InquirySafetyPolicy.cs`
- `OMM.Shared/DecisionSupport/Phase5ResponseContracts.cs`
- `OMM.Shared/DecisionSupport/InquiryIntent.cs`
- `OMM.Shared/EmergencyPrompts/pro-emergency-v1.json`
- `OMM.Shared/EmergencyPrompts/standard-emergency-v1.json`
- `OMM.Shared.Tests/DecisionSupport/Phase5InquiryClassifierTests.cs`

**Check then delete (if only used by Phase 5 CB code):**
- `OMM.Shared/Models/Phase5/Phase5Entities.cs`
- `OMM.Shared/Models/Phase5/Phase5ModelConfiguration.cs`
- `OMM.Public/Data/ApplicationDbContext.Phase5.cs`

**Rewrite in new `OMM.Shared/CrystalBall/` folder:**
- `IAiProvider` + `AiCompletionRequest` + `AiCompletionResult` (rich: token tracking, latency, cost, model used, retryable flag)
- `GeminiAiProvider` (token tracking, latency, cost, circuit breaker awareness)

**Rewrite in existing locations:**
- `OMM.Public/Components/Pages/CrystalBall.razor` → v2.6 single result-page layout
- `OMM.Admin/Components/Pages/Admin/Simulator.razor` → v2.6 simulator for 3-call pipeline
- `OMM.Shared/DecisionSupport/DecisionSupportServiceCollectionExtensions.cs` → register new CB services

**Update (not full rewrite):**
- `OMM.Shared/DecisionSupport/MasterDataResolutionContracts.cs` → decouple `ImpactEvaluationResult` from `Phase5ImpactRule`
- `OMM.Integration.Tests/` → update imports once Phase5 models moved/renamed

**Keep untouched (DecisionPathway — do not touch):**
- `OMM.Shared/DecisionSupport/DecisionPathwayModels.cs`
- `OMM.Shared/DecisionSupport/DecisionPathwayRecord.cs`
- `OMM.Shared/DecisionSupport/DecisionPathwayService.cs`
- `OMM.Shared/DecisionSupport/IDecisionPathwayService.cs`
- `OMM.Shared/DecisionSupport/IDecisionPathwayStore.cs`
- `OMM.Shared/DecisionSupport/IDecisionSignalCatalog.cs`
- `OMM.Shared/DecisionSupport/IPortfolioContextProvider.cs`
- `OMM.Shared/DecisionSupport/DeterministicDecisionEngine.cs`
- `OMM.Shared/DecisionSupport/GoogleAiIntentInterpreter.cs`

---

## Phase 1 — Core Crystal Ball

> **Goal (M2):** Member can submit a question and receive a structured Crystal Ball analysis.
> **Prerequisite:** All of Phase 0 (especially CB-007) must be complete.

| Ticket | Area | Title | Description | Acceptance Criteria | Depends On | Priority | Est. | Status | Assignee | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| **CB-100** | Backend | Create Crystal Ball analysis job service | Build job creation, ID generation, state machine, persistence, cancellation, and retry support. EF Core entity `crystal_ball_analyses` in `OMM.Public/Data/`. | A job can be created, tracked through all states, and resumed or failed safely | CB-002, CB-003 | P0 | 5d | Done | — | Completed 2026-11-25: 10 EF entities, `CrystalBallJobService`, `AddCrystalBallTables` migration generated |
| **CB-101** | Backend | Implement idempotency and duplicate prevention | Add `idempotency_key`, unique constraint, and duplicate-job handling | Retrying the same request does not create duplicate jobs or consume duplicate quota | CB-100 | P0 | 2d | Done | — | Completed 2026-11-25: `ux_cb_analyses_idempotency` unique index + `CreateOrGetExistingAsync` race-safe handling |
| **CB-102** | AI | Build provider-agnostic AI abstraction | Create `IAiProvider`, request/result models, prompt versioning, schema versioning, and provider registry | Application code contains no Gemini SDK or model names | CB-008 | P0 | 4d | Done | — | Provider-neutral request/result contracts and `IAiProvider` are in `OMM.Shared/CrystalBall/`; Gemini is registered behind the interface in shared DI, and Public orchestration consumes only the abstraction. |
| **CB-103** | AI | Build Gemini provider | Implement Gemini API integration, structured output, token usage, error mapping, safety-refusal detection, and timeout handling | Gemini calls succeed and failures map to retryable/non-retryable errors | CB-102 | P0 | 5d | Done | — | Added success JSON/token assertions and HTTP 400 non-retryable and timeout retryability cases to `GeminiAiProviderResilienceTests`; existing cases cover fallback, rate limits, malformed envelopes, and safety refusal. `OMM.Shared.Tests` builds; tests not run per repository instructions. |
| **CB-104** | AI | Build model routing and fallback chain | Configure primary/fallback models per AI purpose and implement routing | If primary model fails, fallback models are attempted within configured limits | CB-102, CB-103 | P0 | 3d | Done | — | Completed 2026-11-25: `ModelRoutingOptions` + `CrystalBall:Ai` in `OMM.Public/appsettings.json` and `OMM.Admin/appsettings.json` |
| **CB-105** | AI | Build Call 1 question-understanding prompt | Implement question classification, entity extraction, time framing, event status, historical references, and data-needs detection | Call 1 returns schema-valid JSON for all golden test questions | CB-001, CB-102 | P0 | 5d | Done | — | Completed 2026-11-25: `Call1QuestionUnderstandingPrompt`, `QuestionUnderstandingService`, `Call1QuestionUnderstandingContracts` |
| **CB-106** | AI | Define Call 1 JSON schema | Create strict JSON schema for Call 1 output | Invalid enums, missing fields, and malformed JSON are rejected | CB-105 | P0 | 2d | Done | — | Completed 2026-11-25: Gemini `responseSchema` + `Call1OutputValidator` + unit tests in `OMM.Shared.Tests` |
| **CB-107** | Backend | Build retrieval service | Retrieve OMM sector taxonomy, company exposure mappings, and authorised portfolio snapshot from OMM DB | Retrieval is bounded, member-scoped, and returns data-coverage status | CB-003, CB-004, CB-007 | P0 | 6d | Done | — | Completed 2026-11-25: `ICrystalBallRetrievalService` + `CrystalBallRetrievalService` (sectors, stocks, historical events, tokenised portfolio) |
| **CB-108** | Integration | Integrate finance data provider | Implement ticker resolution, quotes, company profile, macro snapshot/history, and historical prices behind an adapter | External calls are abstracted and failures do not break the whole analysis | CB-007, CB-107 | P2 | 5d | Skipped | — | Deferred to v2 (Option A selected for v1) |
| **CB-109** | AI | Build Call 2 scenario-analysis prompt | Implement dynamic scenario generation, sector/subsector impacts, portfolio impact reasoning, rumour paths, monitoring triggers, and professional view | Call 2 returns schema-valid JSON and preserves the user's premise | CB-105, CB-107 | P0 | 7d | Done | — | Completed 2026-11-25: `Call2ScenarioMapPrompt`, `ScenarioAnalysisService`, `Call2ScenarioMapContracts` |
| **CB-110** | AI | Define Call 2 JSON schema | Create strict schema for scenario, sector impacts, portfolio impacts, recommendations, sources, and disclaimer | Invalid enums, unknown IDs, and malformed output are rejected | CB-109 | P0 | 3d | Done | — | Completed 2026-11-25: Gemini `responseSchema` + `Call2OutputValidator` + unit tests in `OMM.Shared.Tests` |
| **CB-111** | Backend | Build validation service | Validate JSON schema, enums, IDs, portfolio ownership, calculations, sources, recommendations, and privacy | Invalid or fabricated output is rejected; no partial fabricated result is displayed | CB-106, CB-110 | P0 | 5d | Done | — | Completed 2026-11-25: `Call1OutputValidator`, `Call2OutputValidator`, `Call3OutputValidator` (enum/FK/token/privacy/source checks) |
| **CB-112** | Backend | Build Crystal Ball API | Implement submit, status, result, history, clarification, retry, and feedback endpoints | Member can submit and retrieve an analysis securely | CB-100, CB-111 | P0 | 5d | Done | — | Completed 2026-11-26: authenticated submit/status/result/history/clarification/retry/feedback endpoints; member-scoped response DTOs omit holding IDs and exact portfolio weights; EF feedback migration generated; Public build passes |
| **CB-113** | Frontend | Build Crystal Ball question page | Build question input, examples, portfolio scope selector, submit action, and login gate | Members can submit a question; guests are prompted to log in | CB-112 | P0 | 4d | Done | — | Completed 2026-11-26: authenticated guest/Pro gates, example chips, explicit AI consent and optional portfolio scope, direct orchestration submit |
| **CB-114** | Frontend | Build analysis progress and result page | Build job-status UI, badges, scenario summary, sector table, portfolio table, professional view, monitoring plan, sources, and disclaimer | All result sections render consistently from structured JSON | CB-112 | P0 | 6d | Done | — | Completed 2026-11-26: live persisted-status progress, one-round clarification, sortable sector impacts, portfolio weight bands, recommendations, monitoring plan, historical context, sources, and disclaimer |
| **CB-115** | Admin | Build basic admin logging | Log AI attempts, failures, tokens, latency, model, prompt version, and fallback usage | Admin can search failed jobs and inspect attempt history | CB-100, CB-104 | P1 | 4d | Done | — | Added role-protected `/admin/crystal-ball-logs` search and attempt-history page, parameterized 30-day/100-row query, attempt metadata and fallback display, and desktop/mobile navigation. Does not expose member IDs, questions, or raw provider error messages. Admin project build passes. |
| **CB-116** | QA | Build initial golden test set | Create 30–50 test questions covering what-if, historical, rumour, factual, portfolio, non-finance, and prompt-injection cases | Test set covers all primary intents and key failure paths | CB-105, CB-109 | P0 | 4d | Done | — | Satisfied by `OMM.Shared.Tests/CrystalBall/GoldenQuestionCases.json`: 64 cases spanning all Call 1 intents, English/Malay/Traditional Chinese, portfolio profiles, and required intent/failure tags. `GoldenQuestionCorpusTests` validates uniqueness and coverage; tests not run per repository instructions. |

---

## Phase 2 — Portfolio Intelligence

> **Goal (M3):** Crystal Ball calculates and displays personalised portfolio exposure and recommendations.

| Ticket | Area | Title | Description | Acceptance Criteria | Depends On | Priority | Est. | Status | Assignee | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| **CB-200** | Backend | Build authorised portfolio snapshot service | Create versioned, member-scoped portfolio snapshot with holdings, values, asset types, and snapshot timestamp | Snapshot cannot leak another member's data; snapshot version is traceable | CB-003, CB-107 | P0 | 5d | Done | — | Verified portfolio retrieval filters holdings by the authenticated member and requires portfolio opt-in plus AI consent. Added `cb-portfolio-v1`, persisted snapshot version/time alongside the existing snapshot ID, and exposed those metadata in member result API/UI; generated `20261126032121_AddCrystalBallPortfolioSnapshotMetadata` via EF CLI. Public build passes; migration is unapplied and tests were not run. |
| **CB-201** | Backend | Build portfolio weight engine | Calculate total investable assets, holding weights, sector weights, and concentration | Weights use the defined denominator and are recalculated by OMM, not AI | CB-200 | P0 | 4d | Done | — | Completed 2026-11-25: `CrystalBallRetrievalService` + `ExposurePriorityEngine` |
| **CB-202** | Backend | Build exposure priority engine | Calculate exposure priority score from portfolio weight and AI-proposed sensitivity | Score formula: `Portfolio Weight (%) × Sensitivity Multiplier` (VL=0.1, L=0.3, M=0.5, H=0.8, VH=1.0) | CB-201, CB-109 | P0 | 3d | Done | — | Completed 2026-11-25: `ExposurePriorityEngine` + unit tests in `Call3PortfolioPlaybookTests` |
| **CB-203** | Data | Build company exposure mapping | Create initial OMM-maintained mappings for major Bursa + US companies and scenario themes; Admin UI to maintain | Major holdings have exposure mappings; unmapped holdings are marked insufficient | CB-004 | P0 | 7d | Done | — | Added shared `crystal_ball_stock_sector_mappings` entity/configuration and CLI-generated migration; seed derives default themes from stock subsectors; Admin CRUD maintains theme, sector/subsector, relevance, active state, and audit data; retrieval supplies mappings to Call 2 and privacy-minimised Call 3 context |
| **CB-204** | Backend | Integrate loans and income | Include loan commitments, income stability, cash buffer, and debt-service capacity in portfolio context | Recommendations consider debt and liquidity where data is available | CB-003, CB-200 | P1 | 4d | Done | — | Added consent-gated, member-scoped backend bands for recurring-income records, debt commitments/service, and cash buffer; only categories reach Call 3. Uses recent recurring income and MYR-only comparisons; missing or mixed-currency inputs remain UNKNOWN. Bumped portfolio snapshot and Call 3 prompt versions; added a payload privacy regression test (not run). Full solution build passes; tests were not run. |
| **CB-205** | Backend | Integrate property exposure | Include property valuation, mortgage, rental income, ownership percentage, and property type | Property exposure is represented in portfolio context where available | CB-003, CB-200 | P1 | 4d | Done | — | Added member-scoped property valuation, ownership, net-rent, and mortgage bands to the minimised Call 3 context; unvalued properties remain visible with unknown weights. No addresses, exact amounts, loan details, or ownership percentages are sent to AI. Bumped snapshot/Call 3 prompt versions and added a privacy regression test; full build passes, tests not run. |
| **CB-206** | AI | Build recommendation engine | Generate professional positioning guidance with machine-readable conditions and confidence | No direct buy/sell commands; recommendations respect incomplete suitability data | CB-005, CB-109, CB-201 | P0 | 5d | Done | — | Completed 2026-11-25: `Call3PortfolioPlaybookPrompt`, `PortfolioPlaybookService`, `Call3OutputValidator` |
| **CB-207** | Frontend | Build portfolio impact UI | Build holdings table, portfolio weight, sensitivity, exposure priority, direction, rationale, and monitoring plan | Portfolio impacts display correctly for multi-asset portfolios | CB-114, CB-202 | P0 | 5d | Done | — | Replaced portfolio impact cards with a responsive Bootstrap table showing member-owned holding identifiers, exact OMM-calculated weights and priority scores/bands, AI sensitivity/direction/rationale, and per-holding monitoring triggers. Added a shared score-band helper and threshold regression test; API result now returns the same calculated values. Full solution build passes; tests not run. |
| **CB-208** | QA | Build portfolio test cases | Test empty, single-asset, multi-asset, concentrated, high-debt, and incomplete portfolios | Portfolio calculations and recommendations are correct for all test cases | CB-201, CB-202, CB-206 | P0 | 4d | Done | — | Added Call 3 portfolio QA coverage for empty, single-asset, multi-asset, concentrated, high-debt, and incomplete/unmapped portfolios. Tests assert validated recommendation states, backend-calculated weights and priority scores, and categorical-only resilience context. Full solution build passes; tests not run per repository instructions. |

---

## Phase 3 — Reliability & Scale

> **Goal (M4):** Reliability, caching, cost controls, admin observability, and failure handling are complete.

| Ticket | Area | Title | Description | Acceptance Criteria | Depends On | Priority | Est. | Status | Assignee | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| **CB-300** | Backend | Implement retry and exponential backoff | Add bounded retries, jitter, per-model attempt limits, and total time budget | Transient failures retry safely; non-retryable errors fail immediately | CB-104 | P0 | 3d | Done | — | Gemini provider now retries transient HTTP/network/timeouts/empty replies per model with capped exponential jitter, configured per-purpose total time budget and total-attempt cap; non-retryable HTTP errors and safety refusals stop immediately. Full solution build passes; tests not run per repository instructions. |
| **CB-301** | Backend | Implement circuit breaker | Add provider/model circuit breaker with closed, open, and half-open states | Repeated failures stop new requests; recovery is tested automatically | CB-300 | P0 | 3d | Done | — | Added singleton per-model Closed/Open/Half-Open state, categorized failure windows (availability, safety, schema, latency, empty response), configurable thresholds/window/open duration, and single probe recovery; wired Gemini provider and Call 1/2/3 validation failures. Full solution build passes; tests not run. |
| **CB-302** | Backend | Implement AI failure handling | Handle provider outage, safety refusal, invalid JSON, empty response, timeout, and fallback failure | All AI failures produce controlled user-facing errors and admin logs | CB-104, CB-111 | P0 | 4d | Done | — | Classifies invalid/safety-refused output separately from provider outages, hardens Gemini response parsing, logs controlled failures, preserves Call 3 partial completion and AI attempt persistence, and retries once with a corrective instruction after successful-but-invalid output across Calls 1–3. Full solution build passes; tests not run per repository instructions. |
| **CB-303** | Backend | Implement database failure handling | Handle auth, quota, portfolio, sector-taxonomy, and result-persistence failures | DB failures do not call AI unnecessarily and produce safe errors | CB-100, CB-107 | P0 | 3d | Done | — | Fails closed when authentication, entitlement, quota, portfolio, sector-taxonomy, or result persistence is unavailable. New AI attempts, scenario graphs, sources, and historical references are explicitly inserted; attempt persistence copies avoid stale tracked navigation after failures. A persistence failure records terminal status without replaying the invalid scenario. Widened scenario impact/opportunity labels to 30 characters for the allowed INSUFFICIENT_INFORMATION enum using the generated additive migration `20261126065312_WidenCrystalBallImpactLabels`. Public project build passes; migration not applied here; tests not run. |
| **CB-304** | Backend | Implement external-data degradation | Handle quote, macro, company, historical, and news/search failures gracefully | Analysis continues where possible; missing data is clearly marked | CB-108, CB-107 | P1 | 3d | Not started | — | — |
| **CB-305** | Backend | Implement caching | Cache normalised questions, scenario definitions, sector maps, stock maps, and portfolio exposure results | Similar questions reuse expensive components; portfolio results remain member-specific | CB-105, CB-109, CB-201 | P1 | 5d | Done | — | Added a bounded, process-local cache with hashed keys; caches validated Call 1/2 outputs, reference taxonomy/stock/history DTOs, and Call 3 plus backend-calculated exposures under a member-scoped exact-input key. TTLs are 5–10 minutes; portfolio retrieval stays fresh, and cache hits revalidate AI output and report zero provider usage. Added cache-hit/isolation tests. Full solution build passes; tests not run per repository instructions. |
| **CB-306** | Backend | Implement cost and abuse controls | Add daily quotas, concurrency limits, token budgets, retrieval limits, spend caps, and admin overrides | Cost and abuse controls are enforced and configurable | CB-100, CB-104 | P0 | 4d | Done | — | Added PostgreSQL-advisory-lock per-member active-analysis slots and daily spend reservations, analysis token/output limits, and bounded stock/history/portfolio retrieval. Operator quota resets are configuration-driven via `CrystalBall:Quota:AdminQuotaResetAtUtcByMemberId`. Daily spend cap defaults to disabled and requires valid pricing for every routed model plus a per-analysis reservation; controls fail closed when enabled but misconfigured. Full solution build passes; tests not run per repository instructions. |
| **CB-307** | Admin | Build AI health dashboard | Show provider status, model success rate, latency, errors, fallback rate, token usage, cost, active jobs, and failed jobs | Admin can identify degraded models and provider incidents | CB-115 | P1 | 5d | Done | — | Added an Admin-authorized, read-only 24-hour health dashboard with per-model success/error/fallback rates, latency, schema-output failures, token/cost totals, active/failed jobs, and recent error codes. Queries the public Crystal Ball tables without exposing member IDs or question content; provider status is labeled as last observed request, not an active probe. Added desktop/mobile navigation. Admin project build passes; tests not run per repository instructions. |
| **CB-308** | Admin | Build incident management | Build incident creation, model/provider status, failure counts, recovery time, resolution, and alerts | Admin can manage incidents and change routing/configuration | CB-307 | P1 | 4d | Done | — | Added PostgreSQL-persisted provider/model disable switches, validated primary-route overrides, incident creation/resolution/history with telemetry-derived failure and recovery observations, and active-incident alerts. Added Admin desktop/mobile navigation. Admin project build passes; tests not run per repository instructions. The incident-table migration is generated but unapplied. |
| **CB-309** | Observability | Add metrics, traces, and alerts | Add structured logs, distributed traces, business metrics, and alert thresholds | Key failures and cost anomalies trigger alerts | CB-115, CB-302 | P1 | 4d | Done | — | Added privacy-safe .NET Meter counters/histograms and ActivitySource spans for analysis and provider completion, structured outcome/error logs, and optional OTLP metric/trace export when `OpenTelemetry:Otlp:Endpoint` or `OTEL_EXPORTER_OTLP_ENDPOINT` is configured. The Admin health dashboard now emits alerts for 24-hour provider failure rate, failed analyses, and estimated spend using configurable thresholds. Public and Admin builds pass; tests not run per repository instructions. |
| **CB-310** | QA | Build resilience test suite | Test AI outage, DB outage, external-data outage, invalid output, rate limits, retries, and circuit breaker | All failure paths produce expected user and admin behaviour | CB-302, CB-303, CB-304 | P0 | 4d | Done | — | Added tests for provider outage/fallback, exhausted rate limits, malformed envelopes, safety refusal, output-token caps, corrective retry/usage aggregation, circuit recovery, and entitlement/database unavailability failing closed before Call 1. Full solution build passes; tests not run per repository instructions. External-data outage coverage is deferred with CB-304 to v2. |

---

## Phase 4 — Quality & Launch

> **Goal (M5):** Quality, compliance, pilot, deployment, and rollout are complete.

| Ticket | Area | Title | Description | Acceptance Criteria | Depends On | Priority | Est. | Status | Assignee | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| **CB-400** | QA | Expand golden test suite | Expand to 50–100 questions across all intents, languages, portfolios, and failure cases | Coverage includes all launch-critical paths | CB-116, CB-208, CB-310 | P0 | 5d | Done | — | Added an embedded corpus of 64 synthetic cases spanning all 15 Call 1 intents, English/Malay/Traditional Chinese, portfolio profiles (multi-asset, empty, concentrated, high-debt, missing-data), prompt injection, ambiguity, and missing-data behavior. Added corpus integrity/coverage and per-case classification metadata tests. Verified 64 unique IDs and built OMM.Shared.Tests; tests not run per repository instructions. |
| **CB-401** | QA | Build evaluation harness | Automate schema, hallucination, consistency, cost, latency, and recommendation-quality checks | Evaluation can run against the golden test suite and produce a report | CB-400 | P0 | 5d | Done | — | Added an offline CLI and validator-backed runner for the 64-case corpus. Checks output schemas, forbidden fields/source and sector references/holding-token hallucinations, intent and measurable behavior, consistency, cost, latency, and recommendation quality. Emits JSON reports; makes no AI calls or member-data access. Full solution build succeeded; tests were not run. |
| **CB-402** | Product | Conduct human review | Review sample outputs for quality, balance, uncertainty handling, and recommendation appropriateness | Reviewers approve output quality and identify prompt improvements | CB-401 | P0 | 4d | Blocked | — | Added `docs/CrystalBall-Human-Review-Worksheet.md` with 13 representative synthetic cases and a scoring/sign-off rubric. Cannot complete or claim approval until sanitized captured outputs and an authorized reviewer are supplied. |
| **CB-403** | Compliance | Complete compliance review | Review advice scope, disclaimers, suitability, data use, source handling, and marketing claims | Compliance sign-off obtained or restrictions documented | CB-005, CB-006 | P0 | 4d | Blocked | — | Added `docs/CrystalBall-Compliance-Review-Dossier.md` with preliminary implementation evidence and reviewer decisions. CB-005/006 remain Not started; authorized legal/privacy review, CB-402 sample outputs, and marketing materials are needed for sign-off. |
| **CB-404** | DevOps | Prepare feature flags and rollback | Add Crystal Ball feature flags, kill switch, configuration controls, and rollback plan | Crystal Ball can be disabled without affecting core OMM | CB-100 | P0 | 2d | Done | — | Added Shared `CrystalBall:Feature` options, kill-switch checks in Public UI/API/orchestration, and `docs/CrystalBall-Rollback-Runbook.md`; corrected Call 2 sector-impact persistence and guarded disabled-level logging. Public build passes. |
| **CB-405** | DevOps | Prepare production deployment | Deploy behind feature flag; configure secrets, monitoring, alerts, and backup/restore procedures | Deployment is reversible and observable | CB-404, CB-309 | P0 | 3d | In progress | — | Added `docs/CrystalBall-Production-Deployment-Runbook.md` with Render configuration, disabled-first verification, migration/backup precautions, and monitoring limitations. Actual Render deployment, Neon restore-point confirmation, and external alert verification require operator access; CB-402/403 remain launch gates. |
| **CB-406** | Product | Run internal pilot | Release to internal users or a limited member cohort; collect feedback and monitor quality/cost | Pilot meets quality, reliability, cost, and usability thresholds | CB-401, CB-403, CB-405 | P0 | 5d | Not started | — | — |
| **CB-407** | Product | Launch review and go/no-go | Review launch gates, pilot findings, incidents, cost, compliance, and rollback readiness | All launch gates pass or exceptions are approved | CB-406 | P0 | 2d | Not started | — | — |
| **CB-408** | Product | General availability rollout | Gradually enable Crystal Ball for members; monitor adoption, quality, cost, and incidents | Rollout is controlled and can be paused or rolled back | CB-407 | P0 | 3d | Not started | — | — |

---

## Decisions log

> Record key architectural and product decisions here so any agent picking up work has the full context.

| Decision | Outcome | Date |
|---|---|---|
| Codebase cleanup style | **Super clean rewrite** — delete all superseded Phase 5 Crystal Ball files; keep only used code | 2026-11-24 |
| Database approach | **EF Core entities in `ApplicationDbContext` (`public` schema)** via `dotnet ef migrations add` | 2026-11-24 |
| Schema duplication (scenario family/type/etc.) | **Only on `crystal_ball_scenarios`**, not duplicated on `crystal_ball_analyses` | 2026-11-24 |
| Job state design | `AWAITING_MEMBER_CLARIFICATION` in job status enum; `STAGE_*` in separate `StageState` enum; 5 overlapping granular states dropped | 2026-11-24 |
| US market scope | **Full KLSE + US parity from Day 1** — `CB-007` external data provider is P0 prereq | 2026-11-24 |
| Asset bands (MYR) | `BELOW_RM10K`, `RM10K_TO_RM50K`, `RM50K_TO_RM100K`, `RM100K_TO_RM250K`, `RM250K_TO_RM500K`, `RM500K_TO_RM1M`, `ABOVE_RM1M`, `UNKNOWN` | 2026-11-24 |
| AI model | `gemma-4-31b-it` as configurable default; Gemini provider behind `IAiProvider` abstraction | 2026-11-24 |
| Holding tokens | Opaque, session-scoped, non-guessable tokens sent to AI instead of real holding IDs | 2026-11-24 |
| Portfolio weights to AI | **Weight bands** sent (not exact weights) for privacy | 2026-11-24 |
| Exposure Priority Score formula | `Portfolio Weight (%) × Sensitivity Multiplier` (VL=0.1, L=0.3, M=0.5, H=0.8, VH=1.0) — calculated by OMM, never AI | 2026-11-24 |
| External finance data (CB-007 / CB-108) | **Option A:** Admin-managed master data + one-time PostgreSQL seed (`docs/seed_crystal_ball_master_data.pgsql`); external real-time finance API deferred to v2 | 2026-11-25 |
| Crystal Ball access and quotas | Require authenticated Pro entitlement; product-owner decision (2026-11-29): configure `CrystalBall:Quota` to 5 successful analyses/day and 20/month. `COMPLETED` and `PARTIALLY_COMPLETED` count; failed analyses do not. Appsettings currently specifies 5/day and 20/month. Per-member concurrency, token/retrieval caps, PostgreSQL-locked daily spend reservations, and operator-configured quota reset timestamps are also enforced. `SubscriptionPlan` currently has no Crystal Ball-specific limit field. | 2026-11-29 |
| Historical references and scenario playbook persistence | Add a dedicated per-analysis historical reference table plus scenario JSON/text columns for claim branches, monitoring plan, and disclaimer; generate additive migration `20261125062918_AddCrystalBallHistoricalEventReferences` via EF CLI. | 2026-11-25 |
| Crystal Ball feedback | One member feedback record per analysis, rating 1-5, optional 2,000-character comment; enforce through a unique analysis index and database check constraint. | 2026-11-26 |
| Member UI progress reporting | Add an optional typed progress callback to the orchestration contract; report job status only after its persisted transition so interactive progress is real rather than time-simulated. | 2026-11-26 |
| Company exposure mapping source | Keep official Stock sector classification intact and store business/scenario-theme exposure separately in `crystal_ball_stock_sector_mappings`; relevance is a bounded 0–1 OMM input, not a portfolio calculation. Seed one initial theme per classified stock from its subsector (or sector fallback), with Admin-managed additional themes. | 2026-11-26 |
| Crystal Ball AI circuit breaker | Track failure categories per model in process memory; open a model circuit after its category threshold within the configured failure window, allow one half-open probe after the open duration, and close/reset on a successful provider probe. | 2026-11-26 |
| Legacy Phase 5 impact rules | Retire the unused Admin rules page, CRUD service, evaluator, and EF entities; preserve subscription, inquiry, prompt-management, and DecisionPathway functionality. A generated additive EF migration removes the two obsolete rules tables. | 2026-11-29 |

---

## Invariants (must be followed by all agents)

> These are non-negotiable constraints from the plan and from `AGENTS.md`.

### Crystal Ball invariants
- **AI must NEVER calculate portfolio weights or exposure priority scores** — OMM backend always calculates
- **AI must NEVER return real holding IDs, member IDs, monetary values, or quantities** — holding tokens only
- **OMM must reject any AI-generated URL not in the OMM-retrieved source list**
- **`opportunity_or_risk` must be validated for consistency with `impact_direction`** by OMM backend
- **All sector/subsector mappings from AI must be validated against OMM master tables** before persistence
- **3 AI calls per analysis:** Call 1 (Understand) → OMM retrieval → Call 2 (Scenario Map) → OMM portfolio prep → Call 3 (Portfolio & Playbook) → OMM exposure calc → UI

### AGENTS.md rules
- **Never run `dotnet test` automatically** — ask user or get explicit permission first
- **Never run `git commit` or `git push` automatically** — present changes for review first
- **No emoji icons** — Tabler Icons only (CDN already in `App.razor`)
- **Bootstrap 5.3.x** — keep at latest stable
- **No side-by-side badge/icon + multiline text splits** — always stack banners vertically (badge → text → buttons)
- **EF Core migrations**: Always `dotnet ef migrations add <Name> --project OMM.Public --startup-project OMM.Public` — never hand-craft files, never modify applied migrations; always commit the trio (.cs + .Designer.cs + Snapshot)
- **Master-data audit FKs**: `Sector`, `SubSector`, `Institution`, `Stock`, `Country`, `Exchange`, `Market` — audit fields stored as nullable text, NOT FK to `AspNetUsers`
- **Service placement**: "Could any other project need this?" → Yes/unsure = `OMM.Shared`; Admin-schema-only = `OMM.Admin`; Public-schema-only = `OMM.Public`
- **Dual-environment**: Code must work on local laptop (staging) AND Render hosting (production) — never crash on missing optional files; use `RequireStrict* = true` gates for optional infra

---

## Handoff notes (for other agents)

When picking up this tracker as a new agent:

1. **Read first:** [`docs/CrystalBall-Implementation-Plan-v2.6.md`](./CrystalBall-Implementation-Plan-v2.6.md) — full spec
2. **Read second:** [`AGENTS.md`](../AGENTS.md) and [`.agents/AGENTS.md`](../.agents/AGENTS.md) — mandatory rules
3. **Current state:** `CB-102` provider abstraction, `CB-103` Gemini provider, `CB-115` Admin AI attempt logs, `CB-116` initial golden test set, `CB-200` portfolio snapshot traceability, `CB-204` loans/income context, `CB-205` property context, `CB-207` portfolio impact UI, `CB-302` AI failure handling, `CB-303` database failure handling, `CB-305` caching, `CB-306` cost/abuse controls, `CB-307` AI health dashboard, `CB-308` incident management, `CB-309` observability, `CB-310` resilience tests, and `CB-404` feature switch/rollback preparation are complete, alongside `CB-112` orchestration, `CB-113`/`CB-114` member UI, `CB-203` company exposure mapping, `CB-300` retry/backoff, `CB-301` circuit breaker, and `CB-400` golden test expansion. `CB-405` production deployment preparation is in progress.
4. **Next priority tasks:** Portfolio intelligence is complete through `CB-208`. `CB-304` external-data degradation is deferred to v2. The product owner has directed member availability and near-term production publication with quotas of 5 successful analyses/day and 20/month. CB-402 human review and CB-403 compliance review remain blocked; this release direction is not a substitute for their reviews or sign-offs. CB-405 still requires an authorized operator to deploy, confirm a Neon restore point, and verify monitoring/alert delivery. Crystal Ball migrations remain generated but unapplied; review and apply them using the documented EF CLI workflow before end-to-end verification, and apply the master-data seed before exercising the Admin mapping UI.
5. **External data:** Option A — OMM DB master data only for v1 (no external finance API blocker)
6. **DecisionPathway:** Do not touch any `DecisionPathway*` files — Crystal Ball is a separate feature
7. **Migrations:** Always use `dotnet ef migrations add` — never hand-craft EF files
