# Crystal Ball v2.6 — Compliance Review Dossier

**Scope:** Evidence preparation for CB-403 covering advisory scope, disclaimers, suitability, data use, source handling, and marketing claims. This is not legal advice, a privacy impact assessment, or compliance approval.

## Status

**Pending authorized compliance/privacy review.** CB-005 (advisory scope) and CB-006 (privacy, retention, and access policy) are still Not started in the task tracker. CB-402 output review is also blocked. Do not treat this dossier as a launch sign-off.

## Preliminary implementation evidence

| Area | Evidence inspected | Reviewer follow-up |
|---|---|---|
| Advice scope and recommendations | `OMM.Shared/CrystalBall/Call3PortfolioPlaybookPrompt.cs` limits the response to an enumerated action set and prohibits direct buy/sell instructions. `Call3OutputValidator.cs` validates recommendation enums and requires a disclaimer. | Determine whether the permitted actions (including `AVOID_NEW_ENTRY` and `PARTIAL_PROFIT_TAKING`) and the “professional view” terminology remain within the approved Malaysian regulatory scope. Review actual outputs before approval. |
| User consent | `OMM.Public/Components/Pages/CrystalBall.razor` requires an AI-processing consent checkbox before submission and has a separate portfolio opt-in. The analysis entity stores `MemberAiProcessingConsent`. | Approve the consent wording, processor disclosure, purposes, data categories, retention explanation, withdrawal handling, and whether consent is sufficiently distinct and informed. |
| User-submitted question | `CrystalBallOrchestrationService.cs` passes `request.QuestionText` to Call 1. `Call1QuestionUnderstandingPrompt.BuildUserContent` wraps the text as untrusted input, but no PII/financial-detail redaction was found in that path. The question is stored as `CrystalBallAnalysis.QuestionText`. | Decide whether users must be warned not to submit identifiers or sensitive details and whether deterministic redaction/minimisation is required before external processing and storage. Confirm the provider's handling of submitted prompts. |
| Portfolio minimisation | `Call3PortfolioPlaybookPrompt.BuildUserContent` omits internal holding IDs, exact values, and exact weights; portfolio Call 3 runs only when portfolio opt-in and AI consent are both true and holdings exist. The supplied context still includes tickers, asset type, currency, weight band, OMM sector references, and exposure mappings. | Approve the necessity and consent scope for each field sent to the provider. Confirm the displayed privacy statement matches the actual payload. |
| Suitability | The Call 3 prompt says not to assume a risk profile when suitability data is incomplete. Its optional `memberRiskProfile` parameter accepts a string; the current orchestration call does not supply one, so it defaults to `UNKNOWN`. | Decide which suitability data may be used, whether it must be a controlled enum, and which recommendation states are allowed when suitability is unavailable. |
| Retention and deletion | `CrystalBallAnalysis` stores question text and has nullable `ExpiresAt`. A source search found no `ExpiresAt` assignment or Crystal Ball expiry/retention worker in the inspected service and entity paths. | Set and document retention periods for questions, outputs, sources, audit data, caches, and logs; define deletion/access requests and verify provider-side retention. Confirm with a complete deployment/data inventory. |
| Sources | `Call2OutputValidator` checks source URLs against OMM-retrieved URLs; orchestration rechecks URLs before persistence. The Public UI opens external links with `noopener noreferrer`. | Approve trusted-source criteria, link presentation, required publisher/publication metadata, and handling of unavailable or stale sources. |
| Disclaimers and localization | The Public result page shows a fixed educational disclaimer in addition to the generated Call 3 disclaimer. The checked page contains English fixed copy. | Approve final wording and translations (English, Malay, Traditional Chinese), placement, prominence, and behavior when AI output is partial or unavailable. |
| Logs and administrative access | Validation failures are logged through `LogValidationFailure`; its messages are derived from validator errors. This dossier did not verify deployed log access/retention settings or all admin authorization paths. | Confirm logs exclude or redact submitted text, output excerpts, source URLs, identifiers, and sensitive fields; approve retention, administrator roles, and audit requirements in each environment. |
| Marketing claims | No Crystal Ball marketing copy or campaign material was supplied for review. | Provide all planned landing-page, in-app promotion, and launch messaging; approve claims about accuracy, professional guidance, personalization, and outcomes. |

## Required reviewer decisions

1. Record the approved advisory classification, permitted functionality, recommendation restrictions, and final disclaimer text.
2. Approve a data inventory and purpose for each field processed by Gemini; resolve submitted-question redaction and portfolio-field scope.
3. Set retention, deletion, provider-processing, log-access, and source-link policies, including local/staging and Render production behavior.
4. Review the selected human-review outputs from CB-402 and all external marketing claims.
5. Record reviewer identity, date, evidence/version reviewed, decision, restrictions, and required follow-up work below.

## Sign-off

- Compliance/legal reviewer and role:
- Privacy/data reviewer and role:
- Review date (UTC):
- Application/model/prompt version reviewed:
- Decision — Approve / Approve with restrictions / Reject:
- Approved advisory scope and restrictions:
- Approved data and retention policy reference:
- Required changes before launch:
- Follow-up owner and due date:
- Final sign-off:

CB-403 is complete only after the required authorized reviewers approve the scope and policies or document enforceable restrictions and follow-up work.
