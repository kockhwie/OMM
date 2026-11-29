# CrystalBall Agent Task Pack

Updated: 2026-11-12

## Read this first

This is the self-contained delegation brief for CrystalBall work. It supersedes conflicting old product decisions in `AGENTS.md`, `phase-5-crystalball-revamp-plan.md`, `crystalball-revamp-task-tracker.md`, earlier handoffs, and old prompts only for CrystalBall product behavior. Repository safety, migrations, service placement, preservation, and test rules still apply.

**Current product-owner decisions**

- Build Pro first. Standard is deferred; do not spend implementation time restoring a Standard/Pro split.
- Use three simple member stages: **Understand → Scenario Map → Your Portfolio & Playbook**.
- Hypotheticals and predictions must proceed conditionally without evidence. Evidence helps establish facts but is never a gate to an explicitly assumed scenario.
- The page must show the analysis produced by the engine. No polished generic fallback may masquerade as event-specific analysis.
- When the member asks what the scenario means for their portfolio, match the scenario to recorded holdings. Show relevant direct/indirect exposures, timing, and gaps. If no supported match exists, explain what was checked and why no match was found; incomplete data cannot justify “your portfolio is safe.”
- Reuse Bursa sectors/subsectors and add asset/factor coverage for bonds, currencies, commodities, gold, silver, rates, and other needed classes.
- Pro playbooks can include avoid/reduce/review/prepare/monitor guidance, but each item must be tied to a scenario, condition/trigger, horizon, and member context. Do not invent a number, exposure, or certainty.
- “Batman kills Joker” is redirected as fiction unless the member explicitly asks for a fictional economic thought experiment.
- The four walkthroughs below are acceptance cases, not a closed list of event categories.

**Portfolio walkthrough fixture**: Gold, Maybank, Public Bank, Nestle, Nvidia, Tenaga Nasional, EPF, and an owned property. Unless quantities, weights, valuations, currencies, and dates are supplied by a test fixture, make only qualitative matches and clearly say so.

**Safety and repository constraints**

- Preserve all pre-existing uncommitted work. Do not restore or overwrite unrelated changes.
- Cross-project contracts/services go in `OMM.Shared`; Public UI and Public-user/portfolio access go in `OMM.Public`; Admin curation and simulator UI go in `OMM.Admin`.
- Do not run `dotnet test`, commit, push, or apply migrations automatically. Do not perform DB/schema work until database environment and migration history are verified. If tests/build are not authorized, provide exact owner-run commands and manual checks.
- Do not create a competing Admin migration stream. Any required migration must be generated with EF CLI and committed with designer and snapshot together after DB safety gates.
- Use the shared Public form standards for new forms; stack callouts vertically on mobile.
- Every agent reports files touched, decisions/assumptions, verification performed/not performed, known gaps, and exact handoff to the next task.

## Current implementation state at handoff

A first safety slice has been started in the shared tree:

- `OMM.Shared/DecisionSupport/ImpactPathComposer.cs` now returns an empty path list when no configured path matches; previous category-generated paths were removed.
- `OMM.Public/Components/Pages/CrystalBall.razor` no longer turns unavailable classification into a fake available classification with 0.80 confidence and fake paths. It also no longer invokes the legacy hardcoded Pro insight renderer.
- `docs/crystalball-pro-first-build-plan-2026-11-12.md` is the short product plan.

These edits are **uncompiled and unverified**. Do not assume the remaining code is safe just because those two fallbacks were removed. Other generic scenario/fallback rendering may still exist, and the current page is still the earlier four-stage flow. Inspect the actual current tree before building on it.

## Delivery sequence and agent ownership

Assign one owner per task. Do not have parallel agents edit the same files. Prefer separate worktrees; if agents share one checkout, assign disjoint file ownership and have them return patches before an integrator applies overlapping changes.

### Task 0 — Integrator baseline and dependency owner

**Owns:** plan/tracker coordination only until other contracts land. No broad implementation edits.

**Work:** inspect current status/diff and existing contracts/services; record a file baseline; reconcile names/references; keep the three-stage Pro-first plan authoritative. Maintain the dependency sequence below and integrate only after each agent reports completion.

**Done when:** no user changes were overwritten; interfaces between tasks are agreed; each next task has acceptance criteria and file ownership.

### Task 1 — Pro scenario and transmission contracts

**Owns:** new/updated contracts under `OMM.Shared/DecisionSupport/` (coordinate exact filenames with integrator). Do not edit Razor UI, Admin, or database migrations.

**Build:** versioned bounded contracts for interpretation, scenario branches, typed graph nodes/edges, market/asset factors, Malaysia sector/subsector links, portfolio matches, time windows, countervailing factors, confidence basis, assumptions, and data gaps. Distinguish observed facts/curated relationships from conditional assumptions and unresolved hypotheses. Evidence references are optional on explicit hypothetical paths. Encode zero valid paths as a legitimate result.

**Do not:** define event-name → stock mappings; equate entity-resolution confidence with impact support; require evidence for a hypothetical; force three fixed branches; allow unstated probabilities or numbers.

**Acceptance:** contract validators reject missing IDs, invalid enums, dangling references, malformed ranges, unsupported numeric claims, overlong/unbounded arrays, and invalid paths. Valid no-source hypotheticals can be represented. Batman fiction can be represented as redirect or explicitly fictional economics.

**Handoff:** publish DTO names, invariants, sample JSON for the four walkthroughs, and a short usage note before Task 2 starts.

### Task 2 — Scenario interpreter, graph composer, and prompts

**Depends on:** Task 1 contract approval.

**Owns:** scenario/interpreter/orchestration services and prompt resources in `OMM.Shared/DecisionSupport/`; do not edit the Public page, schema migrations, or Admin UI.

**Build:** a Pro-first orchestration path that accepts ordinary, vague, misspelled, multi-entity, historical, future, hypothetical, disputed, and follow-up questions. Interpret event participants/roles/time/modalities; continue with stated assumptions when a missing fact does not block scenario work; ask at most one high-value clarification when ambiguity materially changes the path. Generate relevant alternative scenarios and conditional mechanisms. Use bounded retrieval/enrichment if configured, but no retrieval dependency for hypothetical reasoning.

**Path rule:** each proposed edge must identify its source/destination, mechanism, condition, direction, timing, and basis. Never traverse to a Bursa issuer or holding merely because a sector or event category matches. Stop and return the missing edge when support is insufficient. Do not fabricate macro paths as an outage fallback.

**Outages:** keep interpretation/provider status explicit. An unavailable model must not be rewritten as a successful high-confidence classification. A deterministic result is allowed only when composed from validated data/relationships and clearly identified as such.

**Acceptance:** four example inquiries produce distinct, relevant structured results; no unrelated branch appears; no-source hypotheticals continue; provider failure returns honest unavailable/partial status; ambiguous entities remain unresolved; prompt injection does not alter policy or schema.

### Task 3 — Dynamic asset and exposure knowledge model

**Depends on:** Task 1 node/edge contract. Coordinate DB design with Task 0.

**Owns:** entity/configuration types and shared knowledge interfaces first. Any Public schema/migration work is a separately approved subtask after environment verification.

**Build:** connect existing `Country`, `Stock`, `Sector`, and `SubSector` records to reusable non-equity asset and factor concepts (e.g. currency, yield curve, commodity, gold/silver, property/REIT, credit, rates). Add effective-dated relationship/exposure facts only where they support actual paths, including conditions, geography, time horizon, and source or assumption basis. Add aliases for broad user terminology without making an alias itself an exposure.

**Do not:** seed one-off event/ticker answers; replace Bursa master data; create Admin migrations for Public schema; apply or handcraft schema changes.

**Acceptance:** graph can express cross-asset and delayed paths; inactive/expired facts are not presented as current; missing exposure data yields a visible coverage gap; no DB change is applied without environment approval.

### Task 4 — Three-stage Pro member UI

**Depends on:** Task 1 contract and Task 2 orchestration interfaces. Can begin with agreed mock payloads while engine is built.

**Owns:** `OMM.Public/Components/Pages/CrystalBall.razor` and narrowly scoped Public styles/components. Do not edit shared engine or DB schema.

**Build:** replace the current member journey with: (1) Understand and correct, (2) Scenario Map, (3) Your Portfolio & Playbook. Render structured result data, not invented copy. Scenario map should make branches/path timing understandable. Exposure severity must use text labels as well as color. Show assumptions, uncertainty, direct vs indirect paths, no-match reasons, missing/stale data, and AI/data unavailable status. Reduce questions to only what materially improves the result.

**Do not:** implement Standard mode in this phase; show legacy static `RenderProInsights`; claim a brief is saved before persistence succeeds; imply portfolio safety from no matches when data coverage is incomplete.

**Acceptance:** each of the four walkthroughs has a member-visible flow/result; unavailable/error states are clear; mobile layout follows repo form and callout rules; keyboard/accessibility basics work; no fake generic section is displayed.

### Task 5 — Portfolio exposure matching and Pro playbook

**Depends on:** Task 1 contract and Task 3 asset/exposure model. Coordinate with Task 4 through DTOs; do not edit its Razor files.

**Owns:** shared matching/playbook services in `OMM.Shared/DecisionSupport/` and Public portfolio data adapter in `OMM.Public/Services/` only if required. No UI or schema edits unless approved.

**Build:** when the member asks for portfolio impact, load actual holdings and map them to graph endpoints using canonical security/asset identities and database sector/subsector classifications. Report amount/weight/date/currency where present and mark unavailable values. Distinguish direct, indirect, peer-only, and no-supported-match. Show delayed pathways only where horizon/conditions support them. Generate Pro actions/checkpoints tied to validated scenario IDs, member objectives/suitability, and explicit triggers. Risk ranks should be explainable and not be probability dressed as severity.

**Acceptance:** fixture portfolio returns relevant and irrelevant matches correctly across all four scenarios; absent weights do not create numeric advice; EPF/property data limitations are explicit; no match is not described as “safe”; every action points to a path, trigger, horizon, and suitability reason.

### Task 6 — Durable brief revisions

**Depends on:** stable contracts from Tasks 1 and 2, portfolio DTO from Task 5.

**Owns:** persistence service and Public-owned schema only after database safety confirmation. No Admin migration stream.

**Build:** immutable analysis revision persistence containing interpretation, scenarios/edges, portfolio snapshot identifiers/as-of/coverage, member corrections, mode, consent/request context, contract/prompt/model versions, provenance references, and generated time. Add idempotent save/reload behavior. “Saved” UI state must follow durable persistence success.

**Before any migration:** reconfirm local/dev/staging/production database identities and migration history; follow repository EF CLI/trio rules; do not apply migrations to shared or production DB. If environment is not verified, complete service/contracts without schema mutation and report the blocker.

**Acceptance:** a saved result can be reloaded reproducibly; retry cannot duplicate a revision unexpectedly; save failure is visible and does not mark complete; prior revisions remain immutable.

### Task 7 — Admin simulator, safety evaluation, and operational telemetry

**Depends on:** orchestration/contract versions from Tasks 1–2; may start with fixtures.

**Owns:** Admin Simulator and evaluation fixtures/metrics, not Public UI or engine rules.

**Build:** run the same orchestration as Public with canned inputs and portfolio personas; test hypotheses, paraphrases, ambiguity, aliases, multi-party entities, unrelated fiction, source conflicts, missing data, outages, and prompt injection. Show branches/paths and explain their supporting basis. Track unsupported path, irrelevant-sector inclusion, entity ambiguity, unavailable rate, portfolio coverage gaps, and user corrections.

**Acceptance:** all four walkthroughs can be reproduced without writes to member data; hard-negative fiction creates no real-world holdings path; unsupported issuer/sector links and fabricated numeric advice are zero in the safety fixture set; outputs identify contract/prompt/engine version.

### Task 8 — Integrator release audit

**Depends on:** Tasks 1–7.

**Owns:** cross-task integration and handoff. Avoid broad refactors.

**Check:** end-to-end data flow, mode Pro-only, all four member-visible outputs, empty-path behavior, outage states, portfolio matching, persistence truthfulness, no unrelated fallbacks, accessibility/mobile, and no conflicting old documentation. Confirm generated migrations are complete and safe if any exist. Do not run tests unless user explicitly authorizes it; hand over exact owner-run build/test/manual steps.

**Done when:** every acceptance item has evidence or is explicitly marked incomplete; no task is called complete from source presence alone.

## Shared copy-paste context for every agent

> You are implementing one bounded CrystalBall task from `docs/crystalball-agent-task-pack-2026-11-12.md`. Read this task pack and `docs/crystalball-pro-first-build-plan-2026-11-12.md` first. The latest product owner decisions here override older conflicting CrystalBall docs/prompts: Pro first, Standard later; three member stages; evidence optional for hypothetical scenarios; portfolio matching is a core member outcome when requested; no generic fabricated event/sector/stock fallback; dynamic cross-asset graph; Pro playbook tied to conditional scenario, triggers, timing, member context. Preserve all unrelated uncommitted work. Respect the exact task file ownership and dependencies. Do not run tests, commit/push, or apply migrations automatically. Before editing, inspect current code because the stated first safety slice is unverified. Return files changed, design decisions, gaps, and verification performed/not performed. Do not claim unverified behavior works.

## Four shared acceptance fixtures

Use these as varied-language seed cases and add paraphrases; they are examples, not the supported-domain limit:

1. `US declared war with Iraq` — hypothetical unless asked to verify current status; conditional alternative paths and timing; portfolio fixture includes possible gold sensitivity and indirect equity/property exposures, none assumed guaranteed.
2. `Maybank buys out remaining stake in Etiqa` — hypothetical deal outcomes; Maybank direct if held; Public Bank peer context only unless evidence supports more; no assumed price, capital ratio, or synergy.
3. `Pakatan Harapan lost election of 2027/2028` — future hypothetical; policy/coalition/budget branches and possible MYR/yield/project channels; no deterministic market direction.
4. `Batman kills Joker` — redirect by default; fictional economics only after clarification/explicit intent; never imply real issuer exposure.
