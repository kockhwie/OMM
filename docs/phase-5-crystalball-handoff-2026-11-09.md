# CrystalBall Revamp Implementation Handoff

Updated: 2026-11-09 (Asia/Kuala_Lumpur)

## Assignment

Continue CrystalBall revamp development in `C:\Users\User\source\repos\OMMv2`. The product goal, decisions, safety boundaries, architecture, and final acceptance criteria are in [the implementation plan](phase-5-crystalball-revamp-plan.md). The ordered near-term path is in [the task tracker](crystalball-revamp-task-tracker.md). The data-preservation and naming record is in [the cleanup inventory](phase-5-crystalball-cleanup-inventory.md).

The job is to continue the in-progress implementation, not to restart from a clean branch. This handoff does not authorize discarding local changes, database mutations, commits, or pushes.

## Current repository facts

- Branch observed: `master`, tracking `origin/master`.
- The working tree is extensively modified and contains both deleted old implementation paths and untracked replacement files. These changes are user work and must be preserved.
- No build, test, browser session, or database inspection was run for this handoff. Current code health and runtime behavior are unknown.
- There are no new migrations evidenced in the current status. Do not infer that the database matches the current model.
- The cleanup inventory dated 2026-11-06 records that the supplied Neon development and production databases are the same database. It also reports existing inquiry rows and seven legacy impact rules. Treat those details as historical and reconfirm read-only before relying on them.
- The prior APP-3 designer/snapshot reconciliation warning has not been proven resolved by this handoff.

## Uncommitted work to protect

`git status` at handoff showed modifications in Admin layout, inquiries, Simulator, master-data mapping, Program/configuration and inquiry endpoints; Public CrystalBall, Decision Pathway content, DbContexts, inquiry capture and configuration; Shared decision support provider/DI/deterministic engine/interpreter contracts and model configuration; and existing tests.

It also showed deleted paths:

- `OMM.Admin/Components/Pages/Admin/Phase5Rules.razor`
- `OMM.Admin/Services/Admin/Phase5RuleAdministrationService.cs`
- `OMM.Shared.Tests/DecisionSupport/Phase5InquiryClassifierTests.cs`
- `OMM.Shared/DecisionSupport/MasterDataResolutionContracts.cs`
- `OMM.Shared/DecisionSupport/Phase5InquiryClassifier.cs`
- `OMM.Shared/DecisionSupport/Phase5InquirySafetyPolicy.cs`
- `OMM.Shared/DecisionSupport/Phase5ResponseContracts.cs`
- `OMM.Shared/Models/Phase5/Phase5ModelConfiguration.cs`

Untracked replacements/additions at handoff included:

- Admin: `ImpactKnowledge.razor`, `ImpactKnowledgeAdministrationService.cs`.
- Shared: `AnalysisBriefContracts.cs`, `AnalysisDraftContracts.cs`, `AnalysisEvidenceContracts.cs`, `EntityResolutionContracts.cs`, `EvidenceClaimFactory.cs`, `EvidenceIntakeContracts.cs`, `EvidenceRetrievalContracts.cs`, `EvidenceReviewContracts.cs`, `ImpactPathComposer.cs`, `InquiryInterpreter.cs`, `InquirySafetyPolicy.cs`, `SavedAnalysisBriefComposer.cs`, `SavedAnalysisBriefContracts.cs`, and `DecisionSupportModelConfiguration.cs` under `OMM.Shared/Models/Phase5/`.
- Tests: `AnalysisBriefContractsTests.cs`, `InquiryInterpreterTests.cs`, and `InquirySafetyPolicyTests.cs`.
- Docs: `crystalball-revamp-task-tracker.md`, `phase-5-crystalball-cleanup-inventory.md`, and `phase-5-crystalball-revamp-plan.md` were untracked at the time of inspection; this handoff file is newly added.

Before editing, rerun `git status --short` and inspect both tracked diffs and untracked files. Do not restore deleted paths blindly: verify the replacement exists, all references compile conceptually, and compatibility/migration reasons are understood. Do not stage or commit these changes unless the owner explicitly asks.

## What is implemented in source (not verified)

- Neutral domain naming has replaced several Phase5-prefixed contracts/services and Admin authoring paths in the worktree. The legacy EF entities/tables and migration history remain compatibility/data concerns.
- Public CrystalBall has expanded interpretation/evidence/analysis stages, optional source URL intake, citation and review-state presentation, candidate entity confirmation, progressive context collection, portfolio consent, and final brief readiness messaging.
- Shared contracts cover evidence packages, source claims, entity mentions, impact paths, analysis drafts, retrieval status, saved briefs, and explicit evidence review.
- The shared evidence retriever is bounded/configurable and is registered through the shared decision-support extension used by Public and Admin. Retrieval does not itself establish verification.
- Entity resolution and impact path composition expose candidates/unresolved mentions and explainable paths to Public/Admin surfaces.
- Saved brief composition/validation currently exists in source and is wired into inquiry completion. The handoff does not establish a durable brief snapshot store.
- Admin Impact Knowledge and Simulator changes exist in source. The handoff does not establish parity, secure review persistence, or completed replacement impact template management.

The repository may contain more implementation than this summary; inspect code before concluding. Presence in source is not proof of correctness or persistence.

## Immediate next action: safe stabilization review

1. Read `AGENTS.md`, the three linked revamp docs, and this handoff.
2. Inspect `git status --short`, `git diff --stat`, `git diff --name-status`, and targeted diffs around Public CrystalBall, Shared decision support, Admin Impact Knowledge/Simulator, DI/config, and DbContexts. Read untracked files directly.
3. Trace DI and call sites end-to-end: input → inquiry interpretation/safety → evidence intake/retrieval → entity resolution/path composition → brief composition → outcome persistence; separately trace Admin Simulator and Admin Impact Knowledge.
4. Find any missing registrations, stale type/file references, behavior gaps, unsupported automatic verification, or accidental removal of legacy access. Do not execute build/test commands unless the owner explicitly authorizes them.
5. Return a concise stabilization report and exact owner-run build/manual checklist. Continue safe code-only fixes if their intent is clear; preserve uncommitted work and report every changed file.

Do not start with an EF migration. A compile/read-through gap can be handled without guessing database state; schema work cannot.

## Database gate before durable review or replacement impact schema

The source already has `EvidenceClaimReview` decision contracts that require an explicit Accepted result before `EvidenceClaim.IsVerified` becomes true. The previously identified next feature slice is a persistence-backed Admin review workflow. Before implementing the durable version:

1. Obtain separate local, Neon development, and Neon production connection identities. The 2026-11-06 inventory says dev and production shared a DB; do not assume this changed.
2. Collect read-only migration history and relevant table counts separately per environment. Preserve inquiry/raw-message/entity-link/outcome data and all existing legacy impact-rule rows.
3. Inspect every Public migration, generated designer, and `ApplicationDbContextModelSnapshot.cs`. Resolve the earlier APP-3 warning without editing an applied migration.
4. Confirm a safe isolated development database/branch and the owner's migration review boundary.
5. Design the review record and workflow before schema generation. Keep retrieval Pending; only an authorized, reasoned, timestamped Accepted review can verify. Rejection, contradiction, staleness, reviewer identity, and source provenance must remain auditable.
6. If schema is required, create it only with `dotnet ef migrations add ... --project OMM.Public --startup-project OMM.Public`, then inspect the generated migration/designer/snapshot trio. Do not apply it to any environment as part of this takeover absent explicit owner authorization and verified target identity.

All shared `public` schema changes belong to `OMM.Public.Data.ApplicationDbContext`. Admin maps those tables but must not create an Admin migration stream. No new migration, backfill, rename, or destructive test against the currently reported shared Neon database.

## Remaining implementation path

Follow the execution map in the plan and tracker. The dependencies are deliberate:

1. Stabilize the unverified working-tree slice.
2. Clear database/environment safety.
3. Persist and secure Admin evidence review, then validate evidence retrieval, freshness, conflicts, and relevance/clarification behavior.
4. Finish candidate-safe multi-entity resolution and bounded provenance-bearing impact paths.
5. Replace exact-pair rules with reusable mechanism/exposure templates and a preserving mapping for legacy rows.
6. Make the complete analysis brief durable, revisable, useful, and reproducible with source/calculation provenance.
7. Complete consented portfolio and server-enforced Standard/Pro gates.
8. Migrate Decision Pathway/history value, complete Admin Simulator and operational controls, then retire legacy surfaces only after parity/count reconciliation.
9. Complete privacy/security/cost/accessibility/deployment evaluation and owner-run verification.

Do not start new rule-pair content. Do not claim numeric outcomes or probabilities without defensible inputs. Standard must retain exact disclosure `Educational information only` and must not emit personal buy/sell/hold guidance. Pro uses `Personalized Pro Advice` and must be server-validated for entitlement, explicit advisory request, suitability, financial context, and data sufficiency. Portfolio context is opt-in for each analysis. The owner's decision to retain Pro advice in the product direction is not evidence that licensing or legal review is complete.

## Verification and collaboration rules

- Repository instructions prohibit automatic `dotnet test`; ask the owner to run tests or obtain explicit authorization in the active turn. Builds should also wait for owner authorization under the current plan's verification cadence.
- Do not commit or push. Present the completed diff and verification status for owner review.
- At the first checkpoint, propose these owner-run builds:

  ```powershell
  dotnet build OMM.Shared\OMM.Shared.csproj --no-restore
  dotnet build OMM.Public\OMM.Public.csproj --no-restore
  dotnet build OMM.Admin\OMM.Admin.csproj --no-restore
  ```

- After successful builds, ask for manual `/crystalball` scenarios: a normal finance event; irrelevant fiction; ambiguous/multi-party event; unknown entity; invalid and reachable public source URL; retrieval unavailable/stale/conflicting; unresolved impact path; no-source conditional output; portfolio consent on/off; Standard and Pro with missing/complete suitability; and Admin Simulator parity.
- Do not mark a phase complete from successful compilation alone. Report unverified checks explicitly.

## Handoff completion reporting

When handing work back, include: changed paths; source behavior completed; build/test/manual status (including anything not run); whether migrations were generated or applied and to which verified environment; row/data preservation status; remaining blockers; and the next exact task. Keep this doc and the tracker aligned when progress changes.
