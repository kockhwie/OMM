using Microsoft.Extensions.Options;
using Npgsql;
using OMM.Shared.CrystalBall;

namespace OMM.Admin.Services.Admin;

public sealed record CrystalBallIncidentRecord(
    Guid IncidentId,
    string Provider,
    string? Model,
    string Severity,
    string Summary,
    DateTimeOffset OpenedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    string? ResolutionNotes,
    long FailureCount,
    DateTimeOffset? LastFailureAtUtc,
    DateTimeOffset? RecoveryAtUtc)
{
    public bool IsResolved => ResolvedAtUtc.HasValue;

    public TimeSpan? RecoveryTime => RecoveryAtUtc is DateTimeOffset recoveredAt
        ? recoveredAt - OpenedAtUtc
        : ResolvedAtUtc is DateTimeOffset resolvedAt
            ? resolvedAt - OpenedAtUtc
            : null;
}

public sealed record CrystalBallIncidentDraft(
    string Provider,
    string? Model,
    string Severity,
    string Summary);

public interface ICrystalBallIncidentService
{
    Task<IReadOnlyList<CrystalBallIncidentRecord>> GetIncidentsAsync(CancellationToken cancellationToken = default);
    Task CreateAsync(CrystalBallIncidentDraft draft, string? actorUserId, CancellationToken cancellationToken = default);
    Task ResolveAsync(Guid incidentId, string? actorUserId, string? resolutionNotes, CancellationToken cancellationToken = default);
}

public sealed class CrystalBallIncidentService(
    NpgsqlDataSource dataSource,
    IOptions<CrystalBallAiOptions> aiOptions,
    TimeProvider timeProvider) : ICrystalBallIncidentService
{
    private static readonly HashSet<string> SeverityValues = ["LOW", "MEDIUM", "HIGH", "CRITICAL"];

    public async Task<IReadOnlyList<CrystalBallIncidentRecord>> GetIncidentsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT incident.incident_id,
                   incident.provider,
                   incident.model,
                   incident.severity,
                   incident.summary,
                   incident.opened_at,
                   incident.resolved_at,
                   incident.resolution_notes,
                   COALESCE(failures.failure_count, 0)::bigint AS failure_count,
                   failures.last_failure_at,
                   recovery.recovered_at
            FROM public.crystal_ball_ai_incidents AS incident
            LEFT JOIN LATERAL (
                SELECT COUNT(*) FILTER (WHERE attempt.status NOT IN ('SUCCEEDED', 'CACHED'))::bigint AS failure_count,
                       MAX(attempt.occurred_at) FILTER (WHERE attempt.status NOT IN ('SUCCEEDED', 'CACHED')) AS last_failure_at
                FROM public.crystal_ball_ai_attempts AS attempt
                WHERE attempt.provider = incident.provider
                  AND (incident.model IS NULL OR attempt.model = incident.model)
                  AND attempt.occurred_at >= incident.opened_at
                  AND (incident.resolved_at IS NULL OR attempt.occurred_at <= incident.resolved_at)
            ) AS failures ON TRUE
            LEFT JOIN LATERAL (
                SELECT MIN(attempt.occurred_at) AS recovered_at
                FROM public.crystal_ball_ai_attempts AS attempt
                WHERE attempt.provider = incident.provider
                  AND (incident.model IS NULL OR attempt.model = incident.model)
                  AND attempt.status = 'SUCCEEDED'
                  AND failures.last_failure_at IS NOT NULL
                  AND attempt.occurred_at > failures.last_failure_at
                  AND (incident.resolved_at IS NULL OR attempt.occurred_at <= incident.resolved_at)
            ) AS recovery ON TRUE
            ORDER BY incident.resolved_at NULLS FIRST, incident.opened_at DESC
            LIMIT 200;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var incidents = new List<CrystalBallIncidentRecord>();

        while (await reader.ReadAsync(cancellationToken))
        {
            incidents.Add(new CrystalBallIncidentRecord(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                ToUtcOffset(reader.GetDateTime(5)),
                reader.IsDBNull(6) ? null : ToUtcOffset(reader.GetDateTime(6)),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.GetInt64(8),
                reader.IsDBNull(9) ? null : ToUtcOffset(reader.GetDateTime(9)),
                reader.IsDBNull(10) ? null : ToUtcOffset(reader.GetDateTime(10))));
        }

        return incidents;
    }

    public async Task CreateAsync(
        CrystalBallIncidentDraft draft,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var provider = draft.Provider.Trim();
        var model = string.IsNullOrWhiteSpace(draft.Model) ? null : draft.Model.Trim();
        var severity = draft.Severity.Trim().ToUpperInvariant();
        var summary = draft.Summary.Trim();

        if (!string.Equals(provider, "Gemini", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The selected AI provider is not configured for Crystal Ball.", nameof(draft));
        }

        if (!SeverityValues.Contains(severity))
        {
            throw new ArgumentException("Select a valid incident severity.", nameof(draft));
        }

        if (summary.Length is 0 or > 500)
        {
            throw new ArgumentException("Incident summary must contain between 1 and 500 characters.", nameof(draft));
        }

        if (model is not null && !GetConfiguredModels().Contains(model, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The selected model is not configured for Crystal Ball.", nameof(draft));
        }

        const string sql = """
            INSERT INTO public.crystal_ball_ai_incidents
                (incident_id, provider, model, severity, summary, opened_at, created_by_user_id)
            VALUES (@incident_id, @provider, @model, @severity, @summary, @opened_at, @actor);
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("incident_id", Guid.NewGuid());
        command.Parameters.AddWithValue("provider", provider);
        command.Parameters.AddWithValue("model", (object?)model ?? DBNull.Value);
        command.Parameters.AddWithValue("severity", severity);
        command.Parameters.AddWithValue("summary", summary);
        command.Parameters.AddWithValue("opened_at", timeProvider.GetUtcNow().UtcDateTime);
        command.Parameters.AddWithValue("actor", (object?)actorUserId ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ResolveAsync(
        Guid incidentId,
        string? actorUserId,
        string? resolutionNotes,
        CancellationToken cancellationToken = default)
    {
        var notes = string.IsNullOrWhiteSpace(resolutionNotes) ? null : resolutionNotes.Trim();
        if (notes?.Length > 1_000)
        {
            throw new ArgumentException("Resolution notes cannot exceed 1,000 characters.", nameof(resolutionNotes));
        }

        const string sql = """
            UPDATE public.crystal_ball_ai_incidents
            SET resolved_at = @resolved_at,
                resolved_by_user_id = @actor,
                resolution_notes = @notes
            WHERE incident_id = @incident_id AND resolved_at IS NULL;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("resolved_at", timeProvider.GetUtcNow().UtcDateTime);
        command.Parameters.AddWithValue("actor", (object?)actorUserId ?? DBNull.Value);
        command.Parameters.AddWithValue("notes", (object?)notes ?? DBNull.Value);
        command.Parameters.AddWithValue("incident_id", incidentId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new InvalidOperationException("The incident was already resolved or could not be found.");
        }
    }

    private HashSet<string> GetConfiguredModels() => aiOptions.Value.ModelRouting.Values
        .SelectMany(routing => routing.Fallbacks.Append(routing.Primary))
        .Where(model => !string.IsNullOrWhiteSpace(model))
        .Select(model => model.Trim())
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static DateTimeOffset ToUtcOffset(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}