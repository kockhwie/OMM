# Crystal Ball v2.6 — Feature Switch and Rollback Runbook

**Scope:** Operator instructions for disabling the Public Crystal Ball feature without stopping unrelated OMM functionality. Applies to OMM.Public on local/staging and Render production.

## Controls

The Public app binds `CrystalBall:Feature`:

| Configuration key | Default | Effect |
|---|---:|---|
| `CrystalBall:Feature:Enabled` | `true` | Enables the feature when the kill switch is not active. |
| `CrystalBall:Feature:KillSwitchActive` | `false` | Immediately blocks the feature when `true`, regardless of `Enabled`. |

These are distinct from `CrystalBall:Ai:Enabled` and `GoogleAi:Enabled`, which control provider availability rather than the member-facing feature.

## Disable Crystal Ball

### Render production

1. Open the OMM.Public service in the Render Dashboard and edit its environment variables.
2. Set `CrystalBall__Feature__KillSwitchActive` to `true` (or set `CrystalBall__Feature__Enabled` to `false`).
3. Save the environment change and allow Render to restart/redeploy OMM.Public.
4. Verify the Public `/crystalball` page shows the temporary-unavailable message and an authenticated `/api/crystal-ball/*` request returns HTTP 503.
5. Confirm unrelated OMM routes remain available.

### Local/staging

Set either environment variable before starting the Public app:

```powershell
$env:CrystalBall__Feature__KillSwitchActive = "true"
dotnet run --project OMM.Public\OMM.Public.csproj
```

For local `appsettings.json` testing, set `CrystalBall:Feature:KillSwitchActive` to `true` and restart the app.

## Re-enable

After the incident is cleared, set `CrystalBall__Feature__KillSwitchActive=false` and `CrystalBall__Feature__Enabled=true`, then restart/redeploy OMM.Public. Verify the page and API are available before announcing recovery.

## Effect and limitations

- The feature page displays a disabled-state notice; no access/entitlement lookup is performed while disabled.
- Authenticated requests to `/api/crystal-ball` routes return HTTP 503 while disabled. Existing analyses remain stored and are not deleted or changed; they are inaccessible through those APIs until re-enabled.
- The orchestration service checks the switch before starting new analyses or clarifications, so direct server-side calls cannot bypass the UI/API gate.
- A request already in progress when the switch changes may finish its current provider request. Render's environment update restarts the process; if immediate cancellation is required, restart/redeploy the service and verify no old instance continues serving requests.
- The feature switch does not disable login, subscriptions, dashboards, or other OMM features. It makes no database or migration changes.
- The current defaults (`Enabled=true`, `KillSwitchActive=false`) preserve the existing behavior. Before a controlled pilot or launch, operators should explicitly configure the desired state in each environment.
