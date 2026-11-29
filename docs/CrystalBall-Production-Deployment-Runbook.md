# Crystal Ball v2.6 - Production Deployment Runbook

**Scope:** Operator checklist for publishing OMM.Public with Crystal Ball available to members under the product owner's 2026-11-29 release decision, validating observability and database recovery readiness, and retaining a rapid kill switch. Applies to Render production with Neon PostgreSQL. This document does not perform a production deployment.

## Release gates

- Deploy the Public and Admin images from the reviewed repository revision using their existing Dockerfiles. Both Dockerfiles expect the repository root as the Render build context.
- Product owner has directed member availability and near-term production publication before `CB-402` human review and `CB-403` compliance review are complete. These reviews remain blocked/open and are not represented as approved; record this as an owner-directed release decision and complete the reviews promptly after release.
- Crystal Ball does not use external market-data services in v1. The source of sector/company data is the OMM database.
- Do not put API keys, database URLs, or other credentials in source control, appsettings files, build arguments, or this runbook. Use Render environment variables for production secrets and .NET User Secrets locally.

## Render configuration

Set or verify these variables in the OMM.Public Render service before publishing. The current owner decision is to make the feature available to members; configure the explicit enablement and quotas below.

| Render variable | Initial value / handling | Purpose |
|---|---|---|
| `CrystalBall__Feature__Enabled` | `true` | Makes member-facing Crystal Ball available under the current owner decision. |
| `CrystalBall__Feature__KillSwitchActive` | `false` | Leave inactive during normal operation; set to `true` for emergency disable. |
| `CrystalBall__Quota__DailyLimit` | `5` | Maximum successful analyses per member per Malaysia-time day. |
| `CrystalBall__Quota__MonthlyLimit` | `20` | Maximum successful analyses per member per Malaysia-time calendar month. |
| `CrystalBall__Ai__Enabled` | `true` when provider use is configured | Crystal Ball provider enablement. |
| `GoogleAi__Enabled` | `true` when provider use is configured | The Gemini provider requires both AI enable flags to be true. |
| `GoogleAi__ApiKey` | Store as a Render secret; never document its value | API key fallback used by the Crystal Ball Gemini provider when `CrystalBall:Ai:ApiKey` is empty. |
| `ConnectionStrings__DefaultConnection` | Keep the current production Neon connection string in Render secrets | Public and Admin must use the intended production database. Do not copy the value into logs or documentation. |
| `OpenTelemetry__Otlp__Endpoint` | Optional; configure only for an approved OTLP receiver | Exports Crystal Ball metrics and traces. The current exporter configuration accepts an endpoint URI; it does not configure exporter authentication headers. |

`GoogleAi:Enabled` and `GoogleAi:ApiKey` may also be used by other existing AI functionality. Do not use them as the Crystal Ball kill switch. The dedicated `CrystalBall:Feature` flags gate this feature without disabling unrelated OMM features. Configure the provider flags and secret before publishing member access; verify the key is stored only as a Render secret.

### Spend controls and cost reporting

- The configured daily provider spend cap is disabled when `CrystalBall:Quota:DailyProviderSpendCapUsd` is zero. Before enabling a positive cap, configure positive `InputUsd` and `OutputUsd` pricing for every primary and fallback model in `CrystalBall:Ai:PricingPerMillionTokens`, and set a positive per-analysis reservation not exceeding the daily cap. Misconfigured enabled spend controls fail closed.
- The Admin health dashboard's estimated-cost alert depends on model pricing being configured. With missing pricing, estimated costs can be reported as zero and the cost alert is not meaningful. Use current provider pricing; do not copy stale prices from an example.
- Keep the alert thresholds in `CrystalBall:Observability` appropriate for the intended traffic and review them before a pilot.

## Pre-deployment database backup and migration check

1. In the Neon dashboard, verify the production project/branch and its backup or point-in-time restore retention for the current plan. Create and record a pre-deployment restore point/branch using the supported Neon workflow. Confirm who is authorized to restore it.
2. Review all pending Public EF migrations in the release. OMM.Public runs `Database.MigrateAsync()` during database initialization, so deployment startup can apply pending migrations automatically. Do not assume a code rollback will undo a database migration.
3. If a migration is unexpected, destructive, or has not been reviewed against a restorable backup, stop deployment and resolve it before proceeding. Never edit an already-applied migration; use a new additive migration for corrections.
4. Do not restore production in place as a routine application rollback. A restore can discard writes made after the restore point. Prefer restoring to a separate Neon branch for inspection, then follow the approved database recovery procedure.

## Deploy with member access enabled

1. Confirm the Public Render service uses `OMM.Public/Dockerfile` and the repository root as build context. Confirm the Admin service uses `OMM.Admin/Dockerfile` with the same build context.
2. Verify production environment variables, quotas (`5` daily and `20` monthly), and the pre-deployment database restore point. Confirm `CrystalBall__Feature__Enabled=true` and `CrystalBall__Feature__KillSwitchActive=false` for member availability.
3. Deploy the reviewed revision to the intended services in Render. Observe build, startup, and database initialization logs; stop and roll back the application release if startup or migrations fail.
4. Verify `https://<public-host>/health/db` returns HTTP 200 with `{"status":"healthy"}`.
5. Open `/crystalball` and verify the member experience loads. With an eligible authenticated account, verify a permitted analysis can be submitted and that the configured quota is enforced. Confirm unrelated Public routes remain available.
6. In OMM.Admin, open `/admin/crystal-ball-health` and `/admin/crystal-ball-incidents` using an authorized admin account. Confirm the dashboard loads and understand that an idle dashboard reports the most recently recorded provider result, not an active Gemini probe.
7. Inspect Render logs for database initialization errors, migration failures, unhandled exceptions, provider failures, and unexpected spend. Confirm expected provider attempts are recorded for member analyses.

## Monitoring and alert delivery

- The Admin Crystal Ball health page provides persisted 24-hour provider/model performance, usage, job status, and threshold alerts. Its alerts are displayed in the dashboard; this code does not send Crystal Ball threshold alerts by email or page an operator.
- `/health/db` checks database availability only; it does not verify Gemini availability or Crystal Ball feature state.
- Configure Render service/deploy notifications and any external uptime/alerting integrations separately in the relevant dashboards. If using OTLP, verify the receiver accepts the configured endpoint and that metrics/traces arrive without including member content or secret values.
- Keep the database incident email path configured independently; it covers database availability and is not a substitute for provider or cost monitoring.

## Member availability and rollback

For the owner-directed release, explicitly set `CrystalBall__Feature__Enabled=true`, keep `CrystalBall__Feature__KillSwitchActive=false`, set the member quotas to 5/day and 20/month, ensure both provider enable flags and the secret are correct, save the Render environment, and allow the service to restart. Verify an eligible member flow, provider attempt records, health dashboard, and cost controls. `CB-402` and `CB-403` remain open follow-up reviews; their status must not be reported as approved.

To disable Crystal Ball, set `CrystalBall__Feature__KillSwitchActive=true` in the Public service environment and allow Render to restart it. Verify the unavailable page, an authenticated API request returning HTTP 503, and unrelated OMM routes. If the application revision itself is faulty, roll back the Render deployment while keeping the feature disabled. Database recovery is a separate, approved operation; use the [feature switch and rollback runbook](./CrystalBall-Rollback-Runbook.md) for the switch behavior.

## Completion evidence

CB-405 is ready to be marked Done only after an operator records the production deployment revision, verifies member availability and the 5/day, 20/month quotas, confirms the Neon restore point and restoration owner, and verifies the configured monitoring/alert-delivery path. This repository change prepares the procedure; it does not perform those environment-specific actions.
