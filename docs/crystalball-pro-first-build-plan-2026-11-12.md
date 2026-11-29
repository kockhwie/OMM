# CrystalBall Pro First Delivery Plan

Updated: 2026-11-12

## Product direction

This document supersedes conflicting CrystalBall product decisions in `phase-5-crystalball-revamp-plan.md` and `crystalball-revamp-task-tracker.md`.

- Build the personalized Pro experience first. Standard is deferred until Pro is complete.
- The first member workflow has three simple stages: **Understand**, **Scenario Map**, **Your Portfolio & Playbook**.
- Hypothetical questions proceed without evidence. Evidence can improve factual context but is never required to model an explicitly conditional scenario.
- A result must flow through to the member page. No category fallback may invent event facts, affected sectors, tickers, or recommendations.
- Portfolio analysis is included when the signed-in member asks to relate the scenario to their portfolio. Use recorded positions and database classifications; display when holdings were valued and report missing coverage. Do not claim no risk when data is incomplete.
- Support equities and Bursa sector/subsector data alongside reusable asset types such as rates, currencies, bonds, commodities, gold, and silver.
- Pro playbooks may include scenario-supported avoid/reduce/review/monitor/prepare guidance. Each item must explain its scenario, trigger, horizon, portfolio relevance, and uncertainty.
- Batman/Joker-style fictional content is redirected unless the user explicitly requests a fictional economic thought experiment.

## Member-visible three-stage flow

### 1. Understand

Show a one-sentence interpretation, whether it is hypothetical/reported/historical/unclear, event participants and roles, and the key assumption. Let the member correct the interpretation. Ask at most one question when ambiguity changes the analysis materially; otherwise state the assumption and continue.

### 2. Scenario Map

Show the event-to-economy pathway as a visual, expandable map. Each path has mechanism, direction (including mixed/uncertain), trigger/assumptions, likely timing, affected markets/assets, Malaysia and Bursa sector/subsector links, countervailing forces, and confidence basis. Use only relevant branches; do not force every inquiry into the same three scenarios. Evidence links are attached when available, but no-source hypotheticals still receive conditional analysis.

### 3. Your Portfolio & Playbook

Match the scenario map to the member's recorded holdings and asset exposures. Rank direct and indirect paths by supported relevance; label levels with text as well as color. Include time windows such as immediate, weeks, and months when justified. If no holding maps, state that no supported exposure was found in the available data and list coverage limits. Give a Pro playbook with conditional review/avoid/prepare/monitor steps and observable triggers, tailored to the member's horizon, liquidity needs, loss capacity, objectives, and position sizes where available.

## Four acceptance walkthroughs

1. **“US declared war with Iraq”**: Treat as a hypothetical unless the user asks for current verification. Analyze plausible conflict, oil/supply, inflation, FX, rates, risk-sentiment, and Malaysia channels as conditional branches. Map only supported portfolio pathways; do not default every war to oil or every asset to a winner/loser.
2. **“Maybank buys out remaining stake in Etiqa”**: Treat as a hypothetical. Show deal completion, delay/rejection, financing/valuation, control and earnings paths. Maybank can be a direct portfolio match; Public Bank is at most a separately labeled peer/sector pathway unless evidence supports a direct connection. Do not assume deal terms or capital effects.
3. **“Pakatan Harapan lost election of 2027/2028”**: Treat as a future hypothetical. Branch by policy continuity/change, coalition stability, budget/regulatory/project implications, and market repricing. Connect to holdings only through supported policy, currency, rate, demand, or issuer exposure paths; do not predict a uniform direction.
4. **“Batman kills Joker”**: Redirect as fictional entertainment by default. If the user clarifies that they want a fictional economics thought experiment, mark assumptions as fictional and do not pass the premise off as a real event.

## Build sequence

1. **Remove fabricated fallbacks and stabilize the flow.** Provider failure stays unavailable; empty validated paths remain empty. Remove legacy hardcoded Pro sector/ticker/allocation advice from the member path.
2. **Deliver three Pro stages.** Make the result page visibly use the interpreted event and scenario output; simplify the current four-step questionnaire. Do not implement Standard in this phase.
3. **Build the typed transmission graph.** Reuse existing Country/Stock/Sector/SubSector records. Add reusable asset/factor/mechanism nodes and effective-dated exposure edges as needed. Every edge records conditions, timing, provenance or explicit scenario assumption, and uncertainty. Bound traversal and show the path to the user.
4. **Portfolio match and playbook.** Resolve user's portfolio against graph endpoints; show direct/indirect/no-supported-match, position weight and valuation as-of, coverage gaps, delayed pathways, and conditional action checkpoints. Do not fetch portfolio data for users who did not ask to relate the scenario to their holdings.
5. **Persist and reproduce.** Save immutable scenario/portfolio brief revisions, inputs, assumptions, model/schema versions, data timestamps, consent/request context, and corrections. Confirm “saved” only after durable persistence.
6. **Admin simulator and quality evaluation.** Use the same orchestration; cover the four walkthroughs, paraphrases, ambiguity, no-source hypotheses, provider/data outages, and prompt injection. Track unsupported/irrelevant links and require zero critical fabricated exposures before release.
7. **Standard later.** Derive educational restrictions and simplified rendering from the validated Pro engine after Pro member flow is working.

## Core output contract

Each scenario node should contain: `id`, `label`, `trigger`, `assumptions`, `mechanisms[]`, `marketFactors[]`, `MalaysiaLinks[]`, `portfolioMatches[]`, `timeWindows[]`, `countervailingFactors[]`, `watchpoints[]`, `confidenceBasis`, `evidenceRefs[]` (optional for hypothetical paths), and `dataGaps[]`.

Each impact edge should contain: `from`, `to`, `relationshipType`, `conditionalMechanism`, `direction`, `timeHorizon`, `conditions`, `supportType` (`observed_data|curated_relationship|scenario_assumption|unresolved`), `supportRefs[]`, `confidenceBasis`, and `lastVerifiedAt` where applicable. A scenario assumption is allowed without a citation but must be labeled as an assumption. A hypothesis must never be rendered as a verified issuer relationship.

Portfolio output should contain: member holding ID, canonical asset ID, quantity/value/weight when available, currency, as-of timestamp, matching path IDs, direct/indirect/none classification, exposure explanation, confidence basis, time windows, and relevant playbook checkpoint IDs. Suppress unsupported precision when portfolio weights or valuations are missing.

## Release checks

- All four walkthroughs show distinct, relevant member-visible results.
- No unrelated sector/issuer/holding path appears when its links are absent.
- No-source hypothetical proceeds conditionally.
- Provider outage does not produce a fake classification or completed analysis.
- Unknown/multiple entities remain ambiguous until resolved; no guessed tickers.
- Portfolio matching uses actual positions and database sector/subsector classifications and displays data coverage/as-of.
- Every Pro playbook recommendation points to a scenario, trigger, and member context.
- No success/saved state appears without its required result/persistence.
- User manually runs build/tests and browser walkthroughs; agent does not run tests automatically.
