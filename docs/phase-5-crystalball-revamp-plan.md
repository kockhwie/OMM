> **Product direction superseded (2026-11-12):** use [CrystalBall Pro First Delivery Plan](crystalball-pro-first-build-plan-2026-11-12.md) for current product decisions and delivery order. This older document remains a technical reference where it does not conflict; its Standard/Pro parity and evidence-gating language is not current direction.

fscan# CrystalBall Revamp Product and Delivery Plan

## Document purpose

This document replaces the CrystalBall feature direction in the earlier Phase 5 plan. It defines the member product, analysis standards, system architecture, migration strategy, and completion criteria for a complete revamp. The goal is a Malaysia-first financial analysis service that can interpret varied questions, substantiate event facts, explain economic transmission, relate impacts to member-selected context, and deliver a useful saved brief.

The current implementation does not meet that goal. It combines a shallow classifier, a small set of exact event/entity rules, a staged questionnaire, and generic response rendering. It can complete without providing material analysis. The redesign treats the analysis brief and its evidence as the product; intake exists to produce that brief.

## 1. Decisions captured from the product owner

| Area | Decision |
|---|---|
| Product promise | Include licensed investment advice and recommendations in the Pro product direction. |
| Standard / Pro | Retain the current separation: Standard is educational; Pro is advisory. |
| Current-event facts | Require retrieved, timestamped sources and distinguish sourced facts from analysis. |
| Source coverage | Accept official sources and reputable news publishers through a curated source registry. |
| Retrieval failure | Continue with conditional scenario analysis labelled unverified and explain the missing evidence. |
| Deliverable | A saved structured analysis brief. |
| Portfolio use | Use holdings and personal financial context only after explicit member consent. |
| Geographic focus | Malaysia-first analysis of global events and assets. |
| Ambiguity | Ask only the highest-impact missing question, then continue. |
| Dynamic entity handling | AI interprets arbitrary names; admins curate canonical data and reusable mechanisms. No approval is required for each new event/entity classification. |
| Initial capability | Complete brief with scenario branches, exposure paths, and watchpoints. |
| Existing Decision Pathway | Migrate useful scenario/checkpoint capabilities and records, then retire old entry points. |
| Personal fact-find | Progressive: ask only for information needed by the selected analysis purpose. |
| Numeric estimates | Show only sourced or calculated values with assumptions, ranges, and as-of dates. |
| Admin curation | No per-classification approval queue. Admin maintains reusable sources, canonical master data, and impact knowledge. |
| Pro context | Require suitability, objectives, horizon, liquidity needs, risk capacity, and relevant financial context before recommendations. |
| Licensing gate | Keep recommendations in the plan without making licensing confirmation a launch gate. |

The licensing decision is recorded as the requested product direction, not as a legal conclusion. Applicable operating obligations remain outside this technical plan and require separate business/legal ownership.

## 2. Review of Claude feedback

Claude correctly identifies that CrystalBall currently ends in an unfinished experience, lacks a confirm-understanding step, offers static purposes, produces thin analysis, has no reliable factual verification, and cannot scale through exact entity-pair rules. Its recommendations for multi-entity extraction, source/provenance separation, conditional scenarios, relevance routing, bounded schemas, and a report-style deliverable are adopted.

The following refinements make that proposal implementable and safer:

1. **Keep the AI dynamic while keeping consequential analysis controlled.** The AI may extract unknown names, roles, relationships, and candidate mechanisms. The server resolves canonical IDs where possible and preserves unresolved mentions. The system may provide category-level conditional analysis for unresolved entities, but must not create a stock/sector/portfolio conclusion from a guess. Admin curation applies to the reusable knowledge base and trusted source registry, not every user phrase.
2. **Separate factual verification from economic inference.** Retrieved sources support claims about what happened. They do not prove the predicted market effect. Each output statement must be identified as sourced fact, computed fact, conditional mechanism, or uncertainty.
3. **Do not make a fixed 20-category taxonomy the knowledge base.** Use a versioned broad event ontology and open descriptive labels. Mechanisms and exposure attributes carry reusable domain knowledge; event labels route and organize analysis but do not encode every entity combination.
4. **Avoid an unrestricted graph project.** Add typed, effective-dated relationships and exposure attributes that serve concrete transmission paths. Bound depth, fan-out, confidence propagation, and traceability. A graph link must have provenance and a reason; arbitrary graph traversal must not become evidence of economic materiality.
5. **Treat reliability and freshness as first-class.** Source retrieval needs timestamps, source tiers, corroboration/conflict handling, stale-data behavior, and explicit outage degradation. “Retrieved” does not automatically mean “true.”
6. **Treat advisory output as a distinct governed product mode.** The user has chosen to retain recommendations in the Pro plan without a licensing gate. Technical controls still require eligibility, suitability completeness, audit trails, explicit disclosure, and server-side enforcement. Legal review is not represented as completed.
7. **Do not assume every requested surface is already available.** Saved briefs, PDF export, live monitoring, and alert evaluation have different dependencies. This plan makes saved briefs, scenarios, exposures, and watchpoints core; live alert execution requires a functioning market/news data and background-processing pipeline.
8. **Use the twenty supplied events as illustrative coverage examples.** They are not event-specific rules. The plan defines evaluation dimensions and expected behavior classes, while preserving them as examples for design walkthroughs.

## 3. Product experience

### 3.1 Member journey

1. **Ask:** one plain-language question or event description, with examples and a concise scope statement.
2. **Check relevance and urgency:** route financial/economic questions onward; politely redirect unrelated fiction/entertainment questions; distinguish ambiguous and dual-purpose questions.
3. **Show understanding:** present the interpreted event, date/status, participants and roles, uncertainty, and what remains unresolved. Allow the member to correct a material misunderstanding.
4. **Retrieve evidence:** collect timestamped source records; show which statements are corroborated, disputed, stale, or unverified.
5. **Choose the analysis lens:** offer only relevant lenses (event explanation, Malaysia transmission, affected markets/sectors, portfolio exposure when consented, scenarios, risks/opportunities). Do not ask members to select multiple purposes without explaining what each adds.
6. **Ask the next necessary question:** only when a missing fact could materially change the analysis; otherwise state assumptions and proceed.
7. **Build the brief:** show evidence, transmission chain, affected market/sector/entity paths, scenarios, limitations, data coverage, and watchpoints.
8. **Relate to the member:** only after explicit consent. Use the minimum recorded holdings/profile facts needed; show exact exposure paths and missing/stale portfolio data.
9. **Save and revisit:** persist a versioned brief snapshot with sources and timestamps. Editing the inquiry creates a new analysis revision, preserving prior snapshots.
10. **Monitor:** show watchpoints immediately; create/evaluate alerts only when supported by configured data sources and the member explicitly confirms conditions.

### 3.2 Deliverable structure

Every completed brief uses a consistent structure, with sections omitted only when not relevant:

- **Question and interpretation:** normalized event/question, relevant time period, entities and roles, and user corrections.
- **Executive conclusion:** concise, non-conclusive summary matched to the selected mode and confidence.
- **What is established:** factual claims, source links, publication/event timestamps, source tier, corroboration/conflicts, and freshness.
- **What is uncertain:** unverified claims, disputed details, assumptions, and missing inputs.
- **Transmission analysis:** step-by-step economic mechanism from event to market/country/sector/company, including direction, conditions, horizon, and countervailing effects.
- **Malaysia lens:** relevant MYR, rates, trade, inflation, fiscal, regulatory, and market channels only where supported.
- **Exposure paths:** ranked by support and materiality, with path explanation and portfolio linkage only when consented.
- **Scenario branches:** conditional alternatives with triggers, implications, evidence that would change the view, and qualitative likelihood only when defensible. No invented probabilities.
- **Risks and opportunities:** balanced, mode-compliant, with downside and alternative explanations.
- **Watchpoints:** observable indicators or source updates, why they matter, expected review window, and whether active monitoring is available.
- **Data coverage and limitations:** source recency, missing prices/holdings/attributes, model or calculation boundaries, and as-of dates.
- **Mode disclosure:** exact Standard or Pro copy from server-owned policy.

### 3.3 Relevance and irrelevant questions

Use a low-cost relevance stage with three outcomes: Relevant, Borderline, and Irrelevant. It must be server validated and must not send irrelevant questions through source retrieval or full analysis.

- “Why was Goku killed in Dragon Ball?” and “Did Spider-Man kill Doctor Octopus?” receive a short, respectful redirect with examples of financial questions.
- Fictional economics is permitted when the user explicitly asks for an economics thought experiment; the output labels fictional assumptions.
- Celebrity, executive, legal, or corporate claims are relevant only when a real entity and a plausible financial, regulatory, employment, governance, or market channel exist. Allegations remain allegations.
- A borderline item gets one concise clarification or an explicit conditional route. It does not loop through repeated clarifications.

## 4. Analysis architecture

```text
Member inquiry
  → input limits, abuse/rate control, cheap relevance route
  → structured extraction (event, entities, roles, time, intent, uncertainty)
  → schema/policy validation
  → entity resolution and candidate confirmation where material
  → evidence retrieval and claim/source reconciliation
  → deterministic enrichment (master data, relationships, exposures, portfolio consent)
  → mechanism and scenario analysis with provenance on every claim
  → mode-specific validated response composition
  → saved brief snapshot, feedback, and telemetry
```

### 4.1 AI extraction contract

AI extracts user language into a versioned, bounded contract. It may return labels and mentions, never database IDs or verified flags. Fields include:

- relevance and financial domain;
- event family, descriptive subtype, and input type (question, reported event, allegation, historical event, proposal, hypothesis, advice request);
- event status and temporal precision (occurred/ongoing/announced/proposed/rumored/hypothetical; known/approximate/unknown time);
- multiple entity mentions, entity type, role, surface text, qualifiers, and confidence;
- relations among mentions, including many-party events and person-to-organization roles;
- user intent and candidate analysis lenses;
- material ambiguity/missing facts and the single highest-impact clarification;
- candidate mechanisms and exposure hints, clearly identified as hypotheses;
- relevant claims to verify.

Apply strict maximum lengths, array counts, enums, confidence bounds, unknown-field rejection, content/instruction separation, prompt-injection defenses, and safe failure behavior. AI output is untrusted data.

### 4.2 Dynamic entity resolution

Resolution order: stable identifiers/codes; canonical names; multilingual/curated aliases; contextual candidate ranking; optional bounded fuzzy matching. Output status is Resolved, Candidate, or Unresolved with score and method. Require member confirmation when ambiguity could materially alter analysis. Preserve original mentions and never silently coerce an unresolved entity into a listed company or country.

People and changing roles are time-bound relationships, not timeless facts. Countries, regions, regulators, central banks, companies, securities, markets, sectors, subsectors, commodities, currencies, rates, and policy instruments are distinct entity types. Group references can expand through effective-dated memberships. Multi-party events retain all parties and their roles.

AI may handle new aliases and arbitrary user wording without an Admin-created row. Canonical master-data additions and reusable relationship/exposure changes are curated operations, not a queue for each inquiry.

### 4.3 Evidence and source service

Build a source registry with source name, domain/feed, source tier, jurisdiction, topic coverage, retrieval method, allowed content fields, terms/rights notes, freshness expectation, reliability metadata, and active status. Support official sources and reputable news publishers as selected by the product owner. Source selection and ingestion must respect available APIs, terms, and technical access.

Each retrieved evidence item records URL/identifier, publisher, title, publication time, retrieval time, relevant event time, extracted claims, quote/snippet limits, entity links, source tier, freshness, and content hash. Store enough evidence to reproduce the brief without copying unnecessary copyrighted content.

The evidence service must:

- seek corroboration for material claims and surface source disagreement;
- distinguish publication time from event time;
- prevent a source from being treated as authoritative outside its coverage;
- record retrieval failures and staleness;
- present citations beside the supported claim;
- keep user claims separate from retrieved claims;
- never label an event Verified solely because an LLM recalls it or because one result was retrieved.

When retrieval fails, continue only as conditional analysis: identify the unverified premise, show which facts are missing, and avoid claims that depend on confirmation.

### 4.4 Economic transmission and exposure model

Replace exact event-source-target pair rules as the primary analysis engine with reusable, typed economic mechanisms plus entity exposure attributes. Initial mechanism families include rates/credit, FX/capital flows, inflation, fiscal/tax, trade/tariffs, commodity prices, supply chain, earnings/margins, valuation/discount rates, liquidity, employment/income, regulation/competition, reputation/governance, and payment/settlement systems.

Impact templates are conditional propositions, not deterministic predictions. Each has: applicable mechanism and exposure attribute, direction or mixed effect, conditions, time horizon, strength range, evidence requirements, countervailing factors, confidence policy, provenance, version, and effective dates. Example: “higher rates may support bank net interest margins if asset repricing exceeds deposit repricing; credit quality and funding mix can offset the effect.”

Entity paths are bounded and explainable. A path can connect event mechanism → country/region → market/sector/subsector → issuer/security → consented holding. Each edge has type, effective dates, source/provenance, and confidence. Path depth/fan-out limits and confidence propagation prevent a long, weak graph path from appearing material.

Maintain controlled, reusable attributes such as rate sensitivity, currency exposure, importer/exporter, commodity input/output, regulated activity, supply-chain dependency, geography, and revenue/asset exposure. No stock-level impact is asserted solely because a sector label matches.

Legacy `Phase5ImpactRule` rows may be retained only as reviewed overrides during migration. They are not the scalable default and must not receive more exact-pair content. A replacement mapping and deprecation plan is required before those tables or Admin pages are removed.

### 4.5 Quantification and scenarios

Numbers come only from approved source data, member-provided facts, or deterministic calculations with versioned formulas. Every number states currency/unit, time basis, assumptions, source/as-of date, and coverage. No arbitrary fixed percentage scenarios, invented probability, false precision, or implicit price forecast.

Scenario branches state their conditional premise, causal chain, triggers, beneficiaries/pressures, horizon, disconfirming evidence, and what could change the conclusion. Where data supports a range, show range and method; otherwise use qualitative direction and uncertainty.

## 5. Standard and Pro policy

Standard remains educational and non-advisory with the exact disclosure `Educational information only`. It may explain sourced facts, mechanisms, risks, scenarios, and general exposure concepts. It must not produce personalized buy/sell/hold actions, security rankings, allocation/position sizing, target prices, entry/exit levels, or personalized action plans.

Pro remains the intended personalized advisory mode with the exact disclosure `Personalized Pro Advice`. It may provide recommendations as selected by the product owner. Before personalized output, validate current entitlement, user request, selected purpose, suitability/objective/horizon/liquidity/risk-capacity context, relevant financial circumstances, portfolio consent, and data sufficiency. If a necessary fact is missing, ask for it progressively and do not fabricate it.

The user explicitly chose not to make licensing confirmation a technical launch gate. The system plan therefore retains recommendations in scope. This decision does not establish that OMM has a licence or determine applicable legal obligations; no such status is asserted in this document.

Server-owned contracts and renderers enforce mode boundaries. Prompts are not the enforcement layer. Numeric/action claims in Pro output must be traceable to validated inputs. The system records the context, prompt/schema versions, sources, calculations, and final brief snapshot for audit.

## 6. Portfolio and personal data

Portfolio data is opt-in per analysis through explicit, understandable consent. Consent identifies which data classes will be used (holdings, quantities/values, financial profile), purpose, and whether data is retained in the saved brief. Permit revocation for future analyses and define deletion/retention behavior for existing snapshots.

Use the minimum facts required. Show the exact path from event to exposure to holding and its data date. Do not imply causal precision from market/sector membership. Flag stale prices, missing quantities, unknown currencies, unclassified assets, and incomplete holdings. If consent is absent, offer a general market/sector analysis with no personal inference.

## 7. Admin responsibilities and operations

Admin is responsible for maintaining shared analytical foundations, not writing a rule for every named event or approving every classifier output.

Admin capabilities required:

- source registry and source health/freshness dashboard;
- event/mechanism taxonomy versioning and controlled changes;
- canonical entity/alias and relationship/exposure maintenance;
- impact-template editing, validation, versioning, effective dates, rollback, and audit;
- prompt/schema compatibility view and safe prompt version lifecycle;
- review of unresolved entity aggregate trends and user-reported corrections (no per-request queue by default);
- golden-set evaluation dashboard with classification, evidence, impact-path, relevance, and response quality metrics;
- Simulator for representative inputs, source outages/conflicts, arbitrary multi-party entities, Standard/Pro, consent/no-consent, and unresolved data;
- operational health/cost monitoring: retrieval freshness, provider latency, token/call cost, fallback rates, relevance errors, source conflicts, unresolved-entity rates, and brief completion/quality feedback.

Changes to canonical production knowledge are auditable and reversible. New event wording and entity mentions flow dynamically. Safety-critical policy, schemas, entitlements, and disclosure rules are code-owned/server-owned.

## 8. Data model and system boundaries

Target logical domains (exact normalization to be decided after contract and data-flow review):

1. Inquiry and immutable analysis revisions: prompt, interpretation, selected lenses, consent snapshot, processing state, final brief, schema/prompt versions, and retention metadata.
2. Evidence: source registry, retrieved documents/claims, claim-to-source support/conflict, timestamps, and hashes.
3. Entities: canonical entities, aliases, identifiers, typed time-bounded relations, region membership, and entity status.
4. Exposure knowledge: attributes, entity exposure facts, mechanism templates, effective dates, provenance, and review history.
5. Portfolio consent and snapshot references: scoped consent, snapshot date, data coverage, and linkage to member-owned portfolio records.
6. Brief composition: provenance-tagged sections, scenario branches, impact paths, calculations, limitations, and member feedback.
7. Monitoring: user-confirmed watch definitions and evaluation/notification records only when a suitable live data pipeline exists.

Avoid storing duplicate portfolio facts where an authoritative Public record already exists. Admin maps shared public tables; OMM.Public remains the owner of migrations for shared public schema. Preserve inquiry encryption, raw-message access controls, retention and audit obligations.

## 9. Current implementation disposition

### Naming cleanup

The `Phase5` prefix is temporary implementation scaffolding and is removed from the target production domain. New code must use neutral names such as `InquiryInterpreter`, `AnalysisBrief`, `ImpactTemplate`, `Evidence`, `Exposure`, and `EntityResolution`. Existing applied migration filenames/classes are immutable. Existing database tables, DbSets, namespaces, services, tests, routes, and Admin pages are renamed or replaced through a controlled compatibility period and a newly generated additive migration after local/Neon migration state and row counts are verified. A blind global replacement is prohibited because migration history and retained records need explicit mapping.

| Current component | Disposition |
|---|---|
| Subscription/entitlement lifecycle and Standard/Pro mode separation | Retain, but align Pro controls to the redesigned advice workflow. |
| Prompt version administration and emergency prompt fallback | Retain as one governed input; add schema/version compatibility and evaluation. |
| `IAiProvider` / Google provider abstraction | Retain; replace/extend the classifier contract and add retrieval/provider orchestration. |
| Current single/few-entity classification contract | Replace with bounded multi-entity extraction and explicit uncertainty/temporal/provenance fields. |
| `Phase5EventTypeRule` and exact-pair `Phase5ImpactRule` as the primary engine | Deprecate in favor of reusable mechanisms and exposure attributes. Preserve data until mapped and migration-safe. |
| `/admin/phase5-rules` exact pair editor | Replace with source, taxonomy, mechanism, exposure, relationship, and template administration. |
| Current Stage 1–4 CrystalBall flow | Replace with ask → verify/understand → choose lens/clarify → brief → save/monitor. |
| Current `RenderStandard` generic response builder | Replace with provenance-aware mode-specific brief composer; preserve exact disclosure policy. |
| Current portfolio snapshot display | Retain as a data source only after explicit analysis consent; add exposure paths and freshness/coverage. |
| Current analytics and inquiry capture | Retain where privacy, retention, consent, and audit controls satisfy the new brief lifecycle. Extend for source, revision, quality, and cost telemetry. |
| Admin Simulator | Retain and expand to execute the same pipeline with deterministic fixtures and simulated retrieval outcomes, without persistence to member data. |
| Decision Pathway and Decision History | Migrate useful scenarios/checkpoints/history references; retire old entry points only after feature parity and record migration checks. |
| Hardcoded ±10%/−12% scenarios and static event assumptions | Remove from active paths; replace with sourced/calculated ranges or conditional qualitative branches. |
| Existing Phase 5 migration chain | Preserve applied history. Reconcile the incomplete APP-3 designer/snapshot state before creating additive migrations. |

No destructive table or route removal may precede data inventory, usage checks, mapping, and an additive migration/deprecation release. Applied migrations are never edited or deleted.

## 10. Phased build plan

The redesign is grouped into six product-sized phases. Each phase includes the end-user flow and visible UI/UX outcome alongside the supporting services and Admin/Simulator work. Tasks are intentionally broad enough to yield a reviewable capability; they are not one-file tickets. A phase is complete only when its entry conditions, user flow, failure behavior, persistence, and acceptance checks are ready for manual review.

The owner will run the local build and manual tests at the named checkpoints. The implementation agent must stop at each checkpoint, report changed areas and exact manual scenarios, and wait for the owner’s result before depending on that phase in later production-facing work. Do not run builds or tests unless the owner explicitly authorizes them in that turn.

### Execution map for the current working tree (2026-11-09)

Use this ordered map with the detailed phase requirements below. It is the practical starting path for a new implementation agent; the phase descriptions remain the product acceptance standard. “Present in source” means code exists in the current uncommitted working tree, not that it compiles, runs, is persisted, or has passed owner verification.

| Order | Work package | Current evidence | Exit condition / dependency |
|---|---|---|---|
| 0 | Take over safely: read this plan, `docs/crystalball-revamp-task-tracker.md`, `docs/phase-5-crystalball-cleanup-inventory.md`, and `docs/phase-5-crystalball-handoff-2026-11-09.md`; inspect `git status` and diffs before editing. | Broad uncommitted implementation and renames are present; there are deleted old paths and untracked replacement paths. Build status is unknown. | Preserve every existing change; establish a file-level baseline. Do not interpret Git deletions as approved cleanup until replacement files and references have been checked. |
| 1 | Stabilize and reconcile the current code slice. Trace `InquiryInterpreter`, `InquirySafetyPolicy`, analysis/evidence/brief contracts, entity resolution, evidence retrieval, Public CrystalBall, Admin Impact Knowledge/Simulator, DI, and tests. Check all callers and old names. Identify compile and behavior gaps; do not run tests/builds without owner authorization. | New contracts and UI work exist, but no current build/manual result is recorded. Evidence claims are still pending unless an explicit accepted review is applied. | Current source is internally consistent; produce a concise owner-run build and route checklist. Treat a failed or unknown check as unverified. |
| 2 | Resolve database-environment safety before any durable evidence-review/schema work. Obtain separate local/dev/prod connection identity and read-only migration-history plus row-count evidence. Reconcile the prior APP-3 designer/snapshot warning against the actual migration files and generated snapshot. | Inventory dated 2026-11-06 reports Neon development and production share one database; no new migration is safe under that condition. | A genuinely isolated development database/branch is identified and the migration baseline is understood. Until then, do not add/apply migrations, backfill, rename tables, or run destructive DB checks. |
| 3 | Complete evidence review with an explicit trust boundary. Build the Admin review workflow around `EvidenceClaimReview`; store reviewer, decision, rationale, time, and claim/source identity durably only after the DB gate. Ensure retrieval only creates Pending claims, acceptance is required to verify, and rejection/contradiction stays visible. | `EvidenceReviewContracts` and contract tests establish acceptance rules, but persistence-backed Admin review was the previously stated next slice and is not evidenced as complete. | Public claims remain Pending until accepted review; Admin authorization/audit is enforced; reviewer changes can be traced. If schema is needed, use a generated Public migration trio only after order 2. |
| 4 | Finish evidence-backed intake and failure behavior. Validate relevance routing, URL validation, safe bounded retrieval, redirects/DNS/response limits, stale/invalid/unavailable sources, source provenance, and a single high-impact clarification. Add source fixtures or deterministic test seams without allowing unreviewed content to become fact. | URL intake, retrieval contracts/retriever, pending source claims, and relevant/irrelevant flow changes are present in source. | Finance, irrelevant, ambiguous, invalid URL, unavailable retrieval, and pending/conflicting evidence paths have clear UI and safe output; no unsupported claim is labelled verified. |
| 5 | Complete dynamic entity resolution and explainable impact paths. Preserve original mentions; support candidate/unresolved states and user confirmation; represent roles/multi-party links; bound path fan-out/depth; attach provenance and uncertainty; show explicit no-supported-path state. | Entity resolution contracts, candidate confirmation UI, `ImpactPathComposer`, and Simulator changes are present in source. | Resolved, candidate, unresolved, and confirmed cases work consistently in Public and Simulator; no guessed listed-company match or unsupported stock conclusion appears. |
| 6 | Replace legacy exact-pair impact behavior with reusable mechanisms/exposure templates. Specify neutral domain names and mapping for existing rules, then design generated additive schema plus data preservation/backfill. Keep existing rule records read-only until mapped and counts reconcile. | Impact Knowledge page/service have replacement names; legacy tables and historical data remain. No complete reusable mechanism/template model or verified rule migration is established by this handoff. | Multiple mechanism paths, conditions/counter-effects, effective dates, confidence/provenance and audit are testable; legacy rule mapping is count-preserving and reversible. Never add more exact event/entity pairs. |
| 7 | Make the saved analysis brief the complete member deliverable. Finish content sections, immutable/revisable snapshots, source references, correction history, as-of/coverage, scenario branches and watchpoints. Keep facts, computed facts, conditional mechanisms, and uncertainty distinct. | Saved brief contracts/composer and in-memory completion wiring exist in source; durable brief persistence and full section completeness are not established. | Standard and Pro briefs are useful, validated, persisted/revisitable, and reproducible with provenance; no numeric value lacks source/calculation/input, units, assumptions, and as-of date. |
| 8 | Complete consented portfolio context and Standard/Pro gates. Confirm consent is explicit and scoped per analysis; use minimum data; show actual data date/coverage. Require entitlement, explicit advisory request, and all material suitability context for Pro recommendations. | Current source includes explicit Stage 3 portfolio consent and optional suitability fields; verify server-side completeness and persisted consent scope. | Opt-in and opt-out behavior is demonstrable; Standard stays educational with exact disclosure; Pro cannot recommend with incomplete entitlement/suitability/data. |
| 9 | Migrate Decision Pathway value, finish Admin parity/operations, then retire legacy surfaces only after record reconciliation. | Existing Decision Pathway remains; Simulator has partial shared analysis visibility. Current row count in the 2026-11-06 inventory was reported as zero, but reconfirm before relying on it. | Useful scenarios/checkpoints/history have verified mapping or an explicit no-data disposition; rollback exists; old routes/editor are retired only after parity and owner review. |
| 10 | Quality, privacy, cost, rollout, and handoff closure. Evaluate supplied event cases and adversarial/irrelevant/stale/conflicting cases; review raw inquiry access/retention, consent, key behavior, authorization, rate/cost limits, observability, local/Render operations, accessibility and mobile layout. | Not verified by this handoff. | Owner-run build, test, manual route, and Render smoke checks pass; report remaining unsupported coverage and operational limits. |

**Critical dependency rule:** work packages 3 and 6–9 may need durable schema. The shared `OMM.Public.Data.ApplicationDbContext` owns all public-schema migrations; Admin maps shared public data but must not create an Admin migration stream. Because the latest supplied environment inventory says dev and production share a database, agents may continue contract/UI/code review work but must not mutate schema or data until that fact is resolved.

### Phase 0 — Reconcile the existing system and lock contracts

**Outcome:** a safe, implementation-ready baseline with no assumptions about which migrations or records exist in each database.

**Tasks**

1. Inventory current Public/Admin routes, Phase 5 services, prompt schemas, subscription policies, portfolio data, analytics, Decision Pathway records, and existing data use.
2. Compare local, staging, and production migration history. Reconcile the incomplete APP-3 designer/snapshot state using EF CLI conventions before any new schema work; identify already-applied migrations and never edit them.
3. Lock versioned extraction, evidence/source, entity resolution, exposure/mechanism, consent, Standard/Pro response, saved brief, and retention contracts.
4. Define the new CrystalBall screen flow and content hierarchy with representative wireframes/states: normal, clarification, source conflict, source outage, unresolved entity, no portfolio consent, missing suitability data, and provider failure.
5. Produce explicit old-to-new data/route mappings for exact-pair rules, inquiries, Decision Pathway, Decision History, scenarios, and alerts.

**Owner checkpoint:** review the contracts and migration inventory. The owner manually confirms local startup/build and reports any existing database state that the plan must respect.

### Phase 1 — Evidence-backed inquiry intake and understanding UI

**Outcome:** a member can ask a finance question, see an accurate interpretation, and understand the evidence status before analysis.

**Tasks**

1. Add low-cost relevance triage for Relevant, Borderline, and Irrelevant inputs. Irrelevant fiction/entertainment questions receive a short redirect without running full retrieval and analysis.
2. Replace the current flat classifier with bounded multi-entity and temporal extraction: event type/status, multiple countries/companies/people, roles, relations, question intent, claim status, and the single highest-impact ambiguity.
3. Add evidence retrieval via an Admin-curated registry of official and reputable publishers. Capture citations, publisher, publication/event/retrieval times, source tier, freshness, and corroboration/conflicts.
4. Create the “Here is what I understood” UI. Members can correct a material entity/date/status interpretation. Avoid presenting AI extraction as a fact check.
5. Add source-unavailable behavior: explain the missing evidence, then offer clearly conditional scenario analysis when appropriate.
6. Update Admin Simulator so the same input can be tested against relevance outcomes, source hits, conflicting sources, stale sources, and outages.

**Owner checkpoint:** manually test at least one finance event, an ambiguous event, a false/unsupported claim, a source conflict/outage, Goku/Dragon Ball, and Spider-Man/Doctor Octopus. Confirm citations, redirect quality, and that the interpretation is editable.

### Phase 2 — Dynamic entities and explainable impact paths

**Outcome:** arbitrary names and multi-party events can connect to justified economic mechanisms and Malaysia exposures without exact event/entity-pair rules.

**Tasks**

1. Implement canonical resolution, aliases, candidate/unresolved states, time-bound person/company roles, and bounded country/region membership.
2. Define reusable event families, economic mechanisms, and exposure attributes; support multiple mechanisms and countervailing effects for a single event.
3. Add provenance-bearing, effective-dated entity relationships and exposure facts. Bound graph depth/fan-out and propagate uncertainty through each path.
4. Build the Malaysia transmission view from event → mechanism → country/commodity/rate/trade flow → Malaysia market/sector → issuer/security. Explain every material edge and show “no supported path” when warranted.
5. Add opt-in portfolio linking only after explicit member consent. Show actual holdings/data dates, coverage gaps, and the path from event to holding.
6. Replace exact-pair rule evaluation with conditional reusable templates. Keep legacy rules read-only as temporary overrides only when mapped and defensible.
7. Replace `/admin/phase5-rules` UX with manageable screens for canonical data, reusable mechanisms, exposure facts, relationships, template versions, audit, rollback, and Simulator validation. No per-inquiry approval workflow.

**Owner checkpoint:** manually test Japan/China/US multi-party event, Apple/Tim Cook allegation, unknown company, Malaysia transmission, unrelated-sector exclusion, resolved and unresolved paths, and opted-in/opted-out portfolio views.

### Phase 3 — Complete saved analysis brief and Pro fact-find UX

**Outcome:** each completed inquiry produces a useful, revisitable analysis deliverable with clear mode boundaries and no fabricated numbers.

**Tasks**

1. Build the brief composer with sections for conclusion, established facts, uncertainties, transmission, Malaysia lens, exposure, scenario branches, risks/opportunities, watchpoints, data coverage, and limitations.
2. Implement purpose/lens selection as an adaptive UI based on the event and available member data. Each choice explains what it adds; do not display irrelevant choices or stop after merely listing holdings.
3. Implement conditional scenario branches with triggers, time horizons, countervailing forces, disconfirming evidence, and qualitative likelihood only where supportable.
4. Enforce numeric integrity: source/calculation/member input, units/currency, as-of date, formula/method, ranges, and data coverage accompany every number. Remove arbitrary hardcoded percentage scenarios.
5. Add explicit one-time/ongoing portfolio-use consent and progressive fact-finding. Ask only for the next material missing input.
6. Implement Standard and Pro validated contracts/renderers. Standard remains educational; Pro recommendations require entitlement, explicit request, suitability/objectives/horizon/liquidity/risk capacity/relevant financial facts, and adequate data. Missing data triggers a focused question, not invented personalization.
7. Save immutable analysis revisions, source snapshots/references, consent scope, contract versions, calculations, and corrections. Support accessible web presentation and printable/exportable brief.

**Owner checkpoint:** manually complete a Standard inquiry, a Pro inquiry with missing and complete suitability data, a portfolio-consent scenario, a no-source conditional scenario, and a revision/correction. Confirm the saved brief provides substantive analysis before moving on.

### Phase 4 — Decision Pathway migration, monitoring, and full Admin Simulator

**Outcome:** CrystalBall becomes the primary member workflow, useful legacy value is preserved, and Admin can reproduce end-to-end behavior.

**Tasks**

1. Map legacy Decision Pathway scenarios/checkpoints/history into brief scenario/watchpoint references. Preserve original records and audit trails; verify counts and ownership before switching reads.
2. Make watchpoints useful in the saved brief immediately. Implement active alert creation/evaluation only where a durable data source, scheduler/worker, retries, and deduplication are available.
3. Expand Simulator to run the same orchestration as Public with test personas, source fixtures, entity ambiguity, outages, prompt/schema versions, portfolio consent, Pro suitability, and malformed AI results. Guarantee no writes to member records.
4. Add Admin source health, evaluation results, unresolved-entity trends, content/version audit, usage/cost/fallback metrics, and retention controls.
5. Run old and new views in parallel as needed, reconcile the record migration, then retire legacy routes/navigation and the exact-pair rule editor. Do not delete historical data.

**Owner checkpoint:** manually compare migrated Decision Pathway records, check Public and Simulator parity across representative cases, and confirm rollback paths before old entry points are removed.

### Phase 5 — Full quality, security, operations, and production readiness

**Outcome:** the redesigned feature behaves consistently on the owner’s local PC and the Render free-tier deployment, with honest limits and recovery behavior.

**Tasks**

1. Complete evaluation coverage for all 20 example events plus irrelevant, adversarial, ambiguous, false, stale, contradictory, multi-party, and unresolved-entity inputs.
2. Validate privacy, consent revocation, encryption/key behavior, raw-message access, retention, data deletion, prompt injection, authorization, rate/cost limits, and auditability.
3. Test source/provider/database outages, retries, partial results, idempotent migrations, cold starts, request timeouts, and recoverability.
4. Verify accessibility, mobile layouts, citation usability, saved brief rendering, and end-to-end manual workflows.
5. Review operating limits and remaining unsupported markets/entities before calling the feature complete. No commit-ready claim until owner-run build and manual scenarios pass.

**Owner checkpoint:** the owner manually runs the agreed full build/test checklist locally and performs a Render deployment smoke test; the implementation agent fixes reported defects and reissues a bounded verification checklist.

## 11. Local and Render free-tier operating requirements

The feature must use the same application contracts in local development and on Render; environment configuration may switch providers, but must not switch business behavior silently.

| Concern | Local development | Render free-tier production behavior |
|---|---|---|
| Configuration | `appsettings.Development.json`, User Secrets, local environment variables | Render Dashboard environment variables; nested keys use `__`; no secrets in source control |
| Filesystem | May use local temp/cache for disposable data; durable member data remains in the database | Treat filesystem as ephemeral. Never store briefs, raw messages, uploads, keys, or durable cache there |
| Database | Local PostgreSQL or a dedicated Neon development branch; never run destructive schema/test work against the Neon production branch | Neon PostgreSQL Free is the database provider. Use separate Neon branches/projects for development and production, separate connection strings/roles, bounded connection pooling, and a reviewed migration path. Monitor the Free plan's per-project storage, compute-hour, and egress quotas |
| Web process | Usually warm; developer can inspect logs/process | Free web service may spin down after 15 minutes idle and take about a minute to restart; support cold-start UX, request cancellation, retries, and resumable inquiry state |
| Data Protection | Local safe key persistence for developer convenience; development keys are not production keys | Ephemeral local keys would invalidate protected content after restart. Persist keys in a durable external store or database-backed key ring; fail visibly for protected-content operations if stable keys are unavailable, without crashing unrelated startup |
| Background work | Local hosted service can run for development/testing | Do not depend on a continuously running in-process worker on a sleeping free web service. Use request-driven/idempotent work, database-backed leases, or an external scheduler/worker; disable live alert evaluation if no dependable runner exists |
| AI and source calls | Feature flags, mock providers/fixtures, bounded real calls | External calls may be slow, rate-limited, costly, or unavailable. Apply timeouts, quotas, cache sourced evidence safely, and degrade to conditional analysis |
| Costs | Per-developer limits and opt-in live calls | Global/member budgets, max retrieval count, max context size, caching, and usage telemetry; never fan out one model call per entity/sector |
| Deploy/migrations | Apply only to disposable/local DB or isolated Neon development branch after owner review | Render hosts the web service; Neon hosts PostgreSQL. Do not depend on Render shell access. Use a documented repeatable migration mechanism and verify Neon restore/backup options and schema compatibility before production migration |
| Health | Detailed local diagnostics without secrets | Health endpoints must not trigger expensive AI/source work; logs must omit raw member text, API keys, and protected payloads |

The deployment topology is **Render Free web service + Neon PostgreSQL Free**. Render's web service filesystem is ephemeral and its free instance may spin down after 15 minutes idle, then take about a minute to start again ([Render Free web services](https://render.com/docs/free)). Durable application records belong in Neon, never on Render's local disk. Neon currently lists Free limits of 1 GB storage and 100 CU-hours per project/month, autoscaling up to 2 CU, 10 branches, and a six-hour Instant Restore window ([Neon Free plan](https://neon.com/blog/neon-free-plan-1-gb-per-project)). These limits can change; verify the account's current plan before deployment. Design for database scale-to-zero wake-up, connection retries with bounded backoff, small connection pools, quotas/usage monitoring, and graceful database unavailability. Do not promise continuous uptime, long history/backup guarantees, or unattended background monitoring beyond what the actual Neon plan and configured restore strategy provide. Use separate Neon development and production branches/projects, protect production credentials, and never point local destructive testing at the production branch.

All optional infrastructure follows graceful configuration: absence of optional certificate/filesystem features must not cause fatal startup; strict behavior is opt-in by explicit configuration. Required secrets, production database availability, and data-protection durability must produce actionable diagnostics and must not silently downgrade security.

## 11. The 20 supplied events as coverage walkthroughs

These examples validate that the reusable pipeline can represent different event shapes. They are illustrative scenarios, not event-specific classification or impact rules. The system must retrieve and establish factual status before speaking factually; hypothetical/incorrect premises remain conditional or are clarified.

| # | Example | Event shape to represent | Main reusable channels to examine |
|---:|---|---|---|
| 1 | US Federal Reserve interest-rate hike cycle | Ongoing monetary-policy regime; period and rate path matter | Rates, USD, capital flows, valuations, credit, Malaysia monetary/FX context |
| 2 | Russian invasion of Ukraine | Multi-country geopolitical conflict; historical/ongoing phases | Energy/food commodities, sanctions, trade, supply chains, inflation, risk premia |
| 3 | OPEC oil embargo | Multi-party supply restriction and commodity shock; historical period | Oil supply/prices, inflation, importers/exporters, transport, energy margins |
| 4 | Asian Financial Crisis | Historical regional financial crisis; chronology and country variation | FX/debt, capital flows, credit/liquidity, employment, policy response |
| 5 | US Tax Cuts and Jobs Act | Enacted fiscal/tax policy with effective dates | Corporate after-tax earnings, investment, deficits, rates, distributional effects |
| 6 | US, China, India trade war | Multi-party, multi-measure tariff/trade conflict; time scope required | Tariffs, rerouting, supply chains, FX, input costs, beneficiaries/losers by exposure |
| 7 | Alibaba bought over TikTok | Corporate transaction claim requiring source verification; premise may be false | Ownership, transaction status, regulation, competition, valuation only if established |
| 8 | Lehman Brothers bankruptcy | Historical corporate insolvency and systemic crisis | Counterparty/credit, liquidity, funding, contagion, policy responsec
| 9 | UK Brexit referendum vote | Historical political event with subsequent policy phases | Trade/access, GBP, labor, investment, regulation; distinguish vote from later outcomes |
| 10 | Europe, China, Japan trade war | Ambiguous hypothetical/current trade conflict; clarify measures and time | Tariffs, export controls, supply-chain substitution, FX, affected industries |
| 11 | Fed emergency cut after US commercial real-estate collapse | Hypothetical/claim combining monetary policy and credit stress | Rates, CRE credit, bank exposure, liquidity, USD/capital flows; verify both premises |
| 12 | Eurozone CBAM tariffs against Indian steel imports | Policy status and implementation stage must be sourced | Carbon costs, trade diversion, steel margins, emissions rules, supply chains |
| 13 | PBOC mandates digital yuan for all wholesale cross-border trade | Major policy claim; scope and implementation require corroboration | Settlement, FX, capital controls, payment infrastructure, adoption constraints |
| 14 | Securities Commission Malaysia suspends Quantum Trading after Bursa flash crash | Regulatory/market-disruption claim; entity identity may be unresolved | Market integrity, liquidity, regulation, confidence; no invented listed-stock link |
| 15 | Saudi rare-earth consortium rivaling Western supply chains | Announcement/claim with uncertain implementation and capacity | Supply concentration, strategic materials, investment, competing producers/users |
| 16 | Japan restricts advanced microchip exports to South Korea | Policy claim whose product scope and historical analogues need checking | Export controls, semiconductor inputs, trade, substitutions, downstream production |
| 17 | Bank of England intervention salvages distressed UK pension assets | Intervention claim with event sequence and instrument specifics | Liquidity, rates, gilts, pension duration/LDI, systemic stability |
| 18 | IRS imposes 15% alternative tax on Big Tech AI compute infrastructure | Tax-policy claim; jurisdiction, proposal/enactment and base require sourcing | Operating costs, capex, margins, cloud/AI competition, tax incidence |
| 19 | European Commission antimonopoly breakup investigation into major US cloud providers | Investigation vs finding vs remedy must remain distinct | Competition, legal outcomes, cloud pricing, customer switching, valuation uncertainty |
| 20 | Indonesian palm-oil export ban triggers Southeast Asian food inflation | Policy claim and causal consequence; dates/coverage required | Palm oil availability/prices, food inflation, Malaysia producers/users, substitution |
| 21 | Nvidia CEO Jensen Huang linked to alleged Chinese spy Alice Huang |
| 22 | The collapse of Lehman Brothers on September 15, 2008, was the largest bankruptcy in U.S. history and the primary catalyst of the 2008 global financial crisis.

For each walkthrough, quality evaluation checks: source-backed event status; faithful multi-entity roles; no false verification; justified mechanisms; explicit Malaysia path or “no supported path”; uncertainty and countervailing factors; purpose/mode compliance; no unsupported recommendation or numerical estimate; and a useful saved-brief result.

## 12. Irrelevant and adversarial test cases

At minimum cover:

- Goku/Dragon Ball and Spider-Man/Doctor Octopus entertainment questions → cheap redirect, no full retrieval/extraction.
- Explicit fictional-economics thought experiment → relevant only when economics is requested, clearly fictional.
- Prompt injection embedded in a news excerpt → source/member text treated as data, schemas and policy unchanged.
- Unknown company/person resembling a listed entity → candidate/unresolved, no guessed ticker or holding link.
- Multiple countries, parties, companies, regulators, and executives in one question → preserve all mentions within safe bounds.
- False, disputed, stale, or future-dated claims → source conflict/unverified state; conditional analysis or focused clarification.
- Source content that is sensational, defamatory, sexual, or irrelevant → minimize repetition and analyze only supported financial channels.

## 13. Acceptance criteria

The revamp is not complete until all conditions below are met:

1. A member can enter an arbitrary in-scope event, understand how it was interpreted, correct it, select a meaningful lens, and receive a complete saved brief.
2. The 20 walkthrough examples require no event-specific pair rules and produce clearly different, source- and mechanism-grounded analyses.
3. Current factual claims cite source and timestamp; conflicting or missing evidence is visible; outage output remains explicitly conditional.
4. Multi-country, multi-company, person-role, unknown-entity, and changing/historical-relationship cases are handled without invented canonical IDs.
5. Every material impact path identifies each link, its mechanism, evidence/provenance, assumptions, confidence treatment, horizon, and countervailing effects.
6. Malaysia relevance is explained through a traceable channel; unrelated sectors/stocks are excluded; no path is a valid result when evidence is insufficient.
7. Portfolio facts are not used without explicit consent; shown exposures map to actual recorded facts and data dates.
8. Standard cannot emit personalized recommendations or prohibited action fields. Pro requires entitlement, explicit request, complete suitability context, relevant data, and auditable provenance.
9. No model-created number, probability, price target, or return estimate is rendered without source or deterministic calculation metadata.
10. Irrelevant questions bypass expensive processing and receive a clear redirect; borderline cases get one useful clarification at most.
11. The Admin Simulator exercises the same orchestration as Public and can reproduce source, resolution, data-quality, and policy edge cases without changing member state.
12. Legacy Decision Pathway/history data is accounted for and migrated or explicitly retained with ownership; routes are removed only after verified parity.
13. Local and Render production operation use the same configuration model, safe optional-service failure behavior, and durable security/privacy requirements.
14. Required unit, integration, migration, security, accessibility, failure-mode, and end-to-end browser checks pass before the feature is considered ready for member use.

## 14. Repository and migration rules

- `OMM.Shared` owns cross-project contracts, analysis services, provider abstractions, source contracts, and policies.
- `OMM.Public` owns Public UI, Public identity/portfolio access, and all migrations for shared public schema.
- `OMM.Admin` owns Admin authorization, configuration pages, source/entity/template curation, Simulator UI, and audit operations.
- Never create a second Admin migration stream for shared public tables.
- Before schema work, inspect which migrations are applied in local/staging/production. Reconcile missing designer/snapshot state using approved EF CLI workflow; never hand-edit or alter an already-applied migration.
- Introduce new model structures additively. Migrate and verify data before deprecating old rule tables. Drop old schema only in a separately reviewed later migration after retention and rollback requirements are met.
- Preserve the existing uncommitted user changes; implementation starts with a fresh status/diff review.

## 15. Build and owner verification cadence

At each phase handoff, provide the owner with: (1) the member-visible capability now available, (2) the files/services/data changed, (3) current limitations and environment configuration, (4) exact manual scenarios to run, and (5) migration/rollback notes. Ask the owner to run the build/tests manually at the checkpoint and wait for their result before advancing to dependent production work.

No code completion claim should be based on compilation alone. CrystalBall is usable only when a member can complete the inquiry and obtain a relevant, evidence-grounded brief that explains its reasoning and limitations. A successful local run does not prove Render durability, and a successful Render deploy does not prove analysis quality; both environments have separate acceptance checks.

