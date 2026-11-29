> **Current direction (2026-11-12):** follow [the Pro-first plan](crystalball-pro-first-build-plan-2026-11-12.md) and [the detailed agent task pack](crystalball-agent-task-pack-2026-11-12.md). Pro first; Standard deferred; three member stages; hypotheticals proceed without evidence; portfolio scenario matching is a core output when requested. Older conflicting direction below is superseded.

# CrystalBall Revamp Task Tracker

Last updated: 2026-11-09

This tracker records source changes observed in the shared working tree. “Present” means code is in the tree; it does not mean it builds, works in a browser, is persisted, or has passed owner verification. See [the current handoff](phase-5-crystalball-handoff-2026-11-09.md) for the detailed takeover path and the current uncommitted file inventory.

## Product goal

Deliver a saved, evidence-aware financial analysis brief for a member's question. It must distinguish sourced facts, calculations, conditional economic mechanisms, and uncertainty; explain relevant Malaysia transmission paths; use portfolio data only with explicit consent; and enforce the educational Standard vs advisory Pro boundary on the server. Intake is successful only when it leads to a useful, bounded, reviewable brief or clearly explains why a brief is preliminary.

## Status legend

- **In tree, unverified**: implementation exists but no current build/manual verification is recorded.
- **Next**: immediate work package, subject to its prerequisite gates.
- **Blocked by environment**: no safe implementation requiring database changes until environment identity is resolved.
- **Not started / incomplete**: required product capability is not demonstrated as complete.
- **Owner check**: the owner must run the listed build or manual scenario; the agent must not run tests automatically.

## Current position

**Takeover/stabilization is next.** The working tree has extensive uncommitted CrystalBall changes, including renamed replacement files and deleted legacy paths. Current compilation and runtime status are unknown. Preserve the current work; inspect references and diffs before editing or restoring/deleting anything.

The latest supplied cleanup inventory (2026-11-06) says Neon development and production currently share a database. No schema migration, data backfill, table rename, or destructive database test may proceed until separate environment identities/connections and read-only migration history/row counts have been established. That inventory is historical evidence and must be reconfirmed by the owner before schema work.

## Work present in source, still unverified

- Neutral analysis brief, draft, evidence package, evidence retrieval, and evidence review contracts.
- Renamed `InquiryInterpreter`, `InquirySafetyPolicy`, `EntityResolutionContracts`, and neutral model configuration in place of old source paths.
- Bounded HTTP source retrieval registration and configuration; submitted URLs enter as unverified/pending claims.
- Multi-entity extraction, entity candidates/confirmation, impact-path composition, and Public stage rendering.
- Saved brief composition and in-memory completion validation; explicit Stage 3 portfolio consent and suitability fields are represented in the flow.
- Admin Impact Knowledge route/service and Simulator coverage of structured analysis data.
- Working-tree changes to inquiry capture, analytics/master-data mappings, Decision Pathway presentation, deterministic engine, prompts/configuration, tests, and user-facing flow.

Evidence review is **not** complete: `EvidenceReviewContracts` requires explicit accepted review, but a persistence-backed authorized Admin review workflow is not present in the file inventory. The new brief wiring is not proof of durable saved brief snapshots. Do not describe either as complete.

## Ordered goal path

Use the execution map in `phase-5-crystalball-revamp-plan.md` as the detailed acceptance path. Near-term order:

1. **Takeover audit:** inspect `git status`, all changed/deleted/untracked paths, and references to renamed symbols. Preserve all existing work and make a file-level baseline before editing.
2. **Stabilize current slice:** trace DI, Public CrystalBall, Admin Impact Knowledge/Simulator, evidence retrieval/review contracts, entity resolution, saved brief composition, and associated tests. Identify gaps and report an owner-run verification checklist. Do not run build/tests absent explicit authorization.
3. **Resolve database safety:** Confirmed Neon is production and local PostgreSQL (`127.0.0.1:neondb_local`) is completely isolated. Schema work is unblocked for local dev.
4. **Scenario-first analysis & optional evidence:** Treat evidence as strictly optional context. No admin approval/review queue required. Proceed directly with conditional financial scenarios if no link or unverified.
5. **Finish dynamic paths & multi-entity resolution:** validate candidate resolution, multi-party events, Malaysia transmission paths, and conditional scenarios.
6. **Replace legacy exact-pair rules with reusable mechanisms:** introduce versioned impact templates and map legacy rule rows.
7. **Complete the saved brief:** render the full plan-defined sections, persist immutable revisions, and link watchpoints.
8. **Enforce consent and product modes:** server-side Standard (`Educational information only`) vs Pro (`Personalized Pro Advice`) enforcement and explicit portfolio consent.
9. **Migrate legacy value & Admin Simulator:** ensure Simulator exercises the same engine with test personas.
10. **Owner verification and closeout.**

## Database and repository guardrails

- Public-schema entities and migrations are owned by `OMM.Public.Data.ApplicationDbContext`; Admin can map shared tables but does not create a second migration stream.
- Generate migrations using the EF CLI. Commit the migration, generated designer, and updated model snapshot together. Never hand-craft migrations or edit applied migrations.
- Do not apply migrations until local, Neon development, and Neon production are separately identified and inventoried. Preserve existing inquiry rows and legacy rule rows.
- Follow the repository's service placement rule: cross-project capabilities/options/contracts belong in `OMM.Shared`, registered through shared extensions called by Public and Admin.
- Preserve local/staging operation without certificates, key vaults, or durable mounts. Render filesystem is ephemeral; optional infrastructure must fail soft unless strict mode is explicitly configured.
- Do not run `dotnet test` automatically. Ask owner to run it or obtain explicit authorization in the active turn. Do not commit or push.
- Maintain new Public forms using `docs/ui-form-standards.md`; stack callout elements vertically on mobile.

## Owner check gates

Once the source stabilization review is complete, ask the owner to run the build commands and route scenarios specified in the handoff. For any later phase, provide a fresh exact checklist. Core cases include normal finance inquiry, irrelevant fiction, ambiguous/multi-party event, unknown entity, invalid/unavailable/stale/conflicting evidence, unresolved path, no-source conditional analysis, portfolio opt-in/opt-out, Standard, Pro missing/complete suitability, brief correction/revision, and Admin Simulator parity.

## Completion definition

CrystalBall is done only when the phase acceptance criteria in `phase-5-crystalball-revamp-plan.md` pass; evidence and analysis are reproducible and mode-safe; the saved brief is useful and revisitable; historical data is reconciled; owner-run verification passes locally and on the agreed deployment path; and unsupported coverage/operational limitations are disclosed. Source code presence alone is not completion.

