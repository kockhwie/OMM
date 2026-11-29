# CrystalBall Pro-First Revamp: Comprehensive Agent Handoff Document

**Date**: 2026-11-16  
**Target Audience**: Incoming AI Agent / Engineering Team  
**Governing Documents**:
- [docs/crystalball-agent-task-pack-2026-11-12.md](file:///c:/Users/User/source/repos/OMMv2/docs/crystalball-agent-task-pack-2026-11-12.md) (Task Pack & Architecture Master)
- [docs/crystalball-pro-first-build-plan-2026-11-12.md](file:///c:/Users/User/source/repos/OMMv2/docs/crystalball-pro-first-build-plan-2026-11-12.md) (Build Sequence & Domain Definitions)
- [AGENTS.md](file:///c:/Users/User/source/repos/OMMv2/AGENTS.md) & [.agents/AGENTS.md](file:///c:/Users/User/source/repos/OMMv2/.agents/AGENTS.md) (Rules 001–010)

---

## 1. Executive Summary & Context

The project is **OMMv2** (an ASP.NET Core 10 / Blazor web platform). We are implementing **CrystalBall**, an investment decision-support scenario engine for Malaysian and global assets.

### Key Product Principles (Non-Negotiable)
1. **Pro Mode First**: Three member-facing stages:
   - **Stage 1**: Understand & Correct (event framing, entity extraction, modality, optional single clarification).
   - **Stage 2**: Scenario Map (multi-branch scenario nodes, transmission edges, Malaysia & Bursa sector/macro channels).
   - **Stage 3**: Your Portfolio & Playbook (direct/indirect/peer-context exposure, contagion scoring, conditional playbook actions).
2. **Scenario-First, Not a Fact-Checker (Rule-009)**:
   - Rumors, hypothetical questions, and "what-if" scenarios (e.g. *"US declared war with Iraq"*, *"Nvidia CEO linked to Alice Huang"*) **must proceed immediately with conditional economic transmission analysis**.
   - External evidence retrieval is strictly optional context; never block or demand source verification before generating financial transmission analysis.
3. **No Fabricated Generic Fallbacks**:
   - Engine honesty: If a path or holding has no supported match, the system must explicitly say why rather than guessing or claiming "your portfolio is safe".
4. **Secret Management Standard (Rule-010)**:
   - **NEVER put API keys in `appsettings.json`**.
   - Development API keys belong **exclusively in .NET User Secrets** (`dotnet user-secrets list --project OMM.Public`).
   - Production API keys are injected via Render **Environment Variables** (`GoogleAi__ApiKey`).
5. **No Automatic `dotnet test`, `git commit`, or `git push`**:
   - Do NOT run tests automatically without user permission.
   - Present all changes for manual review.

---

## 2. Current Implementation State

### Completed & Functional Components
| Component / File | Purpose & Status |
| :--- | :--- |
| **`OMM.Shared/DecisionSupport/ProScenarioTransmissionContracts.cs`** | Task 1 Complete. Full strongly-typed contract definitions for `ProDecisionBrief`, `ProEventInterpretation`, `ScenarioBranch`, `TransmissionEdge`, `ScenarioPortfolioMatch`, `ProPlaybookAction`, etc. |
| **`OMM.Shared/EmergencyPrompts/pro-interpreter-v1.json`** & **`pro-graph-composer-v1.json`** | Validated emergency baseline prompt fixtures for Stage 1 interpretation and Stage 2 graph composition. |
| **`OMM.Shared/DecisionSupport/ProPromptCatalog.cs` & `ProPromptSchemas.cs`** | Task 2 Complete. Embedded JSON schema definitions matching Gemini structured output API specifications. |
| **`OMM.Shared/DecisionSupport/ProInquiryInterpreter.cs`** | Task 2 Complete. Two-stage interpreter: handles pop-culture fiction redirects (*"Batman kills Joker"*), user corrections, and calls `IAiProvider`. |
| **`OMM.Shared/DecisionSupport/ProGraphComposer.cs`** | Composes inquiry-specific conditional pathways, an investor takeaway, and path-linked playbook actions without fixed event templates. |
| **`OMM.Shared/DecisionSupport/ProOrchestrationService.cs`** | Coordinates Stage 1 interpretation and Stage 2 analysis. Provider outages return an explicit unavailable result rather than canned scenario advice. |
| **`OMM.Shared/DecisionSupport/AssetExposureKnowledgeModels.cs`** | Task 3 Complete. DB models connecting Bursa stocks to non-equity assets (Gold, Oil, FX, OPR, etc.) and second-order entity graphs. |
| **`OMM.Shared/DecisionSupport/AssetExposureKnowledgeService.cs`** | Task 3 Complete. Knowledge service resolving asset factor linkages and dependencies. |
| **`OMM.Shared/DecisionSupport/ContagionRiskScoringService.cs`** | Module 2 of Second-Order Contagion: 0–100 mathematical risk scoring model based on revenue dependency, shared collateral, and liquidity. |
| **`OMM.Public/Components/Pages/CrystalBall.razor`** | Task 4 Substantially Built. 3-stage interactive Blazor UI with fixture portfolio toggle, stages 1-3 progress indicator, contagion display, and playbook actions. |

---

## 3. What Was Just Fixed (Before This Handoff)

1. **User Secrets vs. AppSettings Resolution**:
   - The user experienced repeated "AI Provider Unconfigured" notices despite having `GoogleAi:ApiKey` configured in User Secrets.
   - Investigation proved the API key was valid and functional in user secrets (`AIzaSyD...`).
   - The issue was caused by **stale background processes** (PIDs 35184, 23644, 35140) running older assemblies and locking compiled DLLs.
   - All zombie dotnet processes were terminated.
   - Warning remarks were placed in `OMM.Public/appsettings.json` and `OMM.Admin/appsettings.json`.
   - Rule-010 was permanently codified in `AGENTS.md` and `.agents/AGENTS.md`.
 2. **Member-facing analysis quality**:
	- The earlier deterministic scenario fixtures and outage fallback were removed. The graph prompt now requests an inquiry-specific investor takeaway and path-linked actions; when generation is unavailable, the UI states that clearly rather than substituting canned advice.

---

## 4. Remaining Tasks for Incoming Agent

Refer to [docs/crystalball-agent-task-pack-2026-11-12.md](file:///c:/Users/User/source/repos/OMMv2/docs/crystalball-agent-task-pack-2026-11-12.md) for full acceptance details:

### Remaining Task 4 & Task 5: Portfolio Exposure & Playbook Polish
- **Goal**: Fully integrate `ContagionRiskScoringService` and `AssetExposureKnowledgeService` into Stage 3 of `CrystalBall.razor`.
- **Work needed**:
  1. Verify the portfolio fixture mapping (Gold, Maybank, Public Bank, Nestle, Nvidia, Tenaga, EPF, Property).
  2. Ensure "Second-Order Contagion" calculations display properly when a crisis hits a major partner/counterparty (e.g. Nvidia supply shock $\to$ Bursa tech suppliers; or US oil shock $\to$ transport/consumer stocks).
  3. Verify that when no match exists, the UI clearly displays the diagnostic data gaps without asserting false safety.

### Task 6: Durable Brief Revisions & Persistence (UI verification pending)
- **Goal**: Save and reload CrystalBall briefs idempotently.
- **Implemented**:
  - Signed-in CrystalBall inquiries use owned `InquirySession` rows; anonymous inquiries remain non-persisted.
  - Members can save protected immutable revisions with explicit portfolio/suitability consent, then reopen their own unexpired revisions.
  - Retry uses a stable idempotency key; the UI reports saved only after `IProBriefRevisionStore.SaveAsync` succeeds.
  - Reopened briefs preserve analysis and request context; portfolio matches are explicitly recalculated from current data.
- **Verification / remaining work**:
  - `OMM.Public` build succeeded; EF reports no pending model changes.
  - Local EF migration listing reports `20261116012858_AddAssetExposureAndProBriefRevisions` as applied. No migration was applied by this task.
  - Do not claim end-to-end persistence verified until manually saving, reloading, and checking the save-failure UX in the running app. Tests were not run.
- **Rules**:
  - Verify DB migration status before creating or modifying migrations.
  - Do NOT create Admin migrations for Public schema. Use EF CLI (`dotnet ef migrations add ... --project OMM.Public`).
  - Store analysis snapshot with immutable revision history.

### Remaining Task 7: Admin Simulator & Operational Telemetry
- **Goal**: Verify `OMM.Admin/Components/Pages/Admin/Simulator.razor` runs the same Pro orchestration pipeline.
- **Work needed**:
  - Update `Simulator.razor` to invoke `IProScenarioOrchestrator`.
  - Add persona testing for the 4 acceptance scenarios.

### Remaining Task 8: Integrator Release Audit
- Verify end-to-end flow with all 4 acceptance scenarios:
  1. `"US declared war with Iraq"`
  2. `"Maybank buys out remaining stake in Etiqa"`
  3. `"Pakatan Harapan lost election of 2027/2028"`
  4. `"Batman kills Joker"` (redirect test)

---

## 5. Important Instructions for the Next Agent

1. **Check for Running Processes First**:
   If you ever encounter file lock warnings (`MSB3026: Could not copy OMM.Shared.dll because it is being used by another process`), run:
   ```powershell
   Get-Process | Where-Object { $_.ProcessName -like "*OMM*" }
   ```
   and kill stale instances with `Stop-Process -Id <PID> -Force`.
2. **Do NOT Put Secrets in Configuration Files**:
   Never ask the user to put keys into `appsettings.json`. Always check user secrets via:
   ```powershell
   dotnet user-secrets list --project OMM.Public
   ```
3. **Build Command**:
   ```powershell
   dotnet build OMMv2.slnx
   ```
4. **Do NOT run tests automatically**:
   Ask user permission before executing `dotnet test`.
