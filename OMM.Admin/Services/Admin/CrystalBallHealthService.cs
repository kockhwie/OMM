using Microsoft.Extensions.Options;
using Npgsql;
using OMM.Shared.CrystalBall;
using OMM.Shared.DecisionSupport;

namespace OMM.Admin.Services.Admin;

public sealed record CrystalBallModelHealth(
    string Provider,
    string Model,
    string Purpose,
    long ProviderAttempts,
    long SuccessfulAttempts,
    long FailedAttempts,
    long CachedResults,
    long FallbackAttempts,
    long InputTokens,
    long OutputTokens,
    decimal EstimatedCostUsd,
    decimal? AverageLatencyMilliseconds,
    DateTimeOffset? LastAttemptAtUtc)
{
    public decimal? SuccessRatePercent => Rate(SuccessfulAttempts, ProviderAttempts);
    public decimal? ErrorRatePercent => Rate(FailedAttempts, ProviderAttempts);
    public decimal? FallbackRatePercent => Rate(FallbackAttempts, ProviderAttempts);

    private static decimal? Rate(long count, long total) => total == 0 ? null : Math.Round(count * 100m / total, 1);
}

public sealed record CrystalBallRecentFailure(
    Guid AnalysisId,
    string Provider,
    string Model,
    string Purpose,
    string? ErrorCode,
    DateTimeOffset OccurredAtUtc);

public sealed record CrystalBallHealthAlert(
    string Code,
    string Severity,
    string Title,
    string Description,
    decimal? ObservedValue,
    decimal? Threshold);

public sealed record CrystalBallHealthSnapshot(
    DateTimeOffset WindowStartUtc,
    DateTimeOffset RefreshedAtUtc,
    bool ProviderEnabled,
    string ConfiguredProvider,
    string ProviderStatus,
    DateTimeOffset? LastProviderAttemptAtUtc,
    IReadOnlyList<CrystalBallModelHealth> Models,
    long ProviderAttempts,
    long SuccessfulAttempts,
    long FailedAttempts,
    long CachedResults,
    long FallbackAttempts,
    long InputTokens,
    long OutputTokens,
    decimal EstimatedCostUsd,
    decimal? AverageLatencyMilliseconds,
    long SchemaValidationFailures,
    long TotalAnalyses,
    long ActiveJobs,
    long FailedJobs,
    IReadOnlyList<CrystalBallRecentFailure> RecentFailures,
    IReadOnlyList<CrystalBallHealthAlert> Alerts)
{
    public decimal? SuccessRatePercent => Rate(SuccessfulAttempts, ProviderAttempts);
    public decimal? ErrorRatePercent => Rate(FailedAttempts, ProviderAttempts);
    public decimal? FallbackRatePercent => Rate(FallbackAttempts, ProviderAttempts);
    public decimal? SchemaValidationFailureRatePercent => Rate(SchemaValidationFailures, TotalAnalyses);

    private static decimal? Rate(long count, long total) => total == 0 ? null : Math.Round(count * 100m / total, 1);
}

public interface ICrystalBallHealthService
{
    Task<CrystalBallHealthSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}

public sealed class CrystalBallHealthService(
    NpgsqlDataSource dataSource,
    IOptions<CrystalBallAiOptions> aiOptions,
    IOptions<GoogleAiOptions> googleAiOptions,
    IOptions<CrystalBallObservabilityOptions> observabilityOptions,
    ILogger<CrystalBallHealthService> logger,
    TimeProvider timeProvider) : ICrystalBallHealthService
{
    private static readonly TimeSpan MetricsWindow = TimeSpan.FromHours(24);

    public async Task<CrystalBallHealthSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var refreshedAt = timeProvider.GetUtcNow();
        var windowStart = refreshedAt.Subtract(MetricsWindow);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var models = await LoadModelHealthAsync(connection, windowStart, cancellationToken);
        var latestAttempt = await LoadLatestAttemptAsync(
            connection,
            aiOptions.Value.Provider,
            windowStart,
            cancellationToken);
        var (activeJobs, failedJobs, schemaValidationFailures, totalAnalyses) =
            await LoadJobHealthAsync(connection, windowStart, cancellationToken);
        var failures = await LoadRecentFailuresAsync(connection, windowStart, cancellationToken);

        var providerAttempts = models.Sum(model => model.ProviderAttempts);
        var successfulAttempts = models.Sum(model => model.SuccessfulAttempts);
        var failedAttempts = models.Sum(model => model.FailedAttempts);
        var cachedResults = models.Sum(model => model.CachedResults);
        var fallbackAttempts = models.Sum(model => model.FallbackAttempts);
        var inputTokens = models.Sum(model => model.InputTokens);
        var outputTokens = models.Sum(model => model.OutputTokens);
        var estimatedCost = models.Sum(model => model.EstimatedCostUsd);
        var latencySamples = models
            .Where(model => model.AverageLatencyMilliseconds.HasValue && model.ProviderAttempts > 0)
            .ToArray();
        decimal? averageLatency = latencySamples.Length == 0
            ? null
            : latencySamples.Sum(model => model.AverageLatencyMilliseconds!.Value * model.ProviderAttempts) /
              latencySamples.Sum(model => model.ProviderAttempts);

        var providerEnabled = aiOptions.Value.Enabled && googleAiOptions.Value.Enabled;
        var status = !providerEnabled
            ? "Disabled"
            : latestAttempt is null
                ? "No recent telemetry"
                : string.Equals(latestAttempt.Value.Status, "SUCCEEDED", StringComparison.OrdinalIgnoreCase)
                ? "Last request succeeded"
                : "Last request failed";

        var alerts = BuildAlerts(
            failedAttempts,
            providerAttempts,
            failedJobs,
            estimatedCost,
            observabilityOptions.Value);
        if (logger.IsEnabled(LogLevel.Warning))
        {
            foreach (var alert in alerts)
            {
                if (alert.Threshold is decimal threshold)
                {
                    logger.LogWarning(
                        "Crystal Ball observability alert {AlertCode}: {AlertDescription} Observed {ObservedValue}; threshold {AlertThreshold}.",
                        alert.Code,
                        alert.Description,
                        alert.ObservedValue,
                        threshold);
                }
                else
                {
                    logger.LogWarning(
                        "Crystal Ball observability alert {AlertCode}: {AlertDescription} Observed {ObservedValue}; any failed analysis triggers this alert.",
                        alert.Code,
                        alert.Description,
                        alert.ObservedValue);
                }
            }
        }

        return new CrystalBallHealthSnapshot(
            windowStart,
            refreshedAt,
            providerEnabled,
            aiOptions.Value.Provider,
            status,
            latestAttempt?.OccurredAtUtc,
            models,
            providerAttempts,
            successfulAttempts,
            failedAttempts,
            cachedResults,
            fallbackAttempts,
            inputTokens,
            outputTokens,
            estimatedCost,
            averageLatency,
            schemaValidationFailures,
            totalAnalyses,
            activeJobs,
            failedJobs,
            failures,
            alerts);
    }

    private static List<CrystalBallHealthAlert> BuildAlerts(
        long failedAttempts,
        long providerAttempts,
        long failedJobs,
        decimal estimatedCostUsd,
        CrystalBallObservabilityOptions options)
    {
        var alerts = new List<CrystalBallHealthAlert>();
        if (providerAttempts >= options.MinimumProviderAttemptsForFailureRateAlert)
        {
            var failureRate = Math.Round(failedAttempts * 100m / providerAttempts, 1);
            if (failureRate >= options.FailureRateAlertPercent)
            {
                alerts.Add(new CrystalBallHealthAlert(
                    "PROVIDER_FAILURE_RATE",
                    "danger",
                    "Provider failure rate is elevated",
                    $"The 24-hour provider error rate is {failureRate:N1}% across {providerAttempts:N0} attempts.",
                    failureRate,
                    options.FailureRateAlertPercent));
            }
        }

        if (failedJobs > 0)
        {
            alerts.Add(new CrystalBallHealthAlert(
                "FAILED_ANALYSES",
                "warning",
                "Failed analyses were recorded",
                $"{failedJobs:N0} Crystal Ball analysis job(s) failed during the last 24 hours.",
                failedJobs,
                null));
        }

        if (options.DailyEstimatedCostAlertUsd > 0 && estimatedCostUsd >= options.DailyEstimatedCostAlertUsd)
        {
            alerts.Add(new CrystalBallHealthAlert(
                "DAILY_ESTIMATED_COST",
                "warning",
                "Estimated AI spend reached its alert threshold",
                $"Estimated provider spend over the last 24 hours is {estimatedCostUsd:N4} USD.",
                estimatedCostUsd,
                options.DailyEstimatedCostAlertUsd));
        }

        return alerts;
    }

    private async Task<IReadOnlyList<CrystalBallModelHealth>> LoadModelHealthAsync(
        NpgsqlConnection connection,
        DateTimeOffset windowStart,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT provider,
                   model,
                   ai_purpose,
                   COUNT(*) FILTER (WHERE status <> 'CACHED')::bigint AS provider_attempts,
                   COUNT(*) FILTER (WHERE status = 'SUCCEEDED')::bigint AS successful_attempts,
                   COUNT(*) FILTER (WHERE status NOT IN ('SUCCEEDED', 'CACHED'))::bigint AS failed_attempts,
                   COUNT(*) FILTER (WHERE status = 'CACHED')::bigint AS cached_results,
                   COALESCE(SUM(input_tokens) FILTER (WHERE status <> 'CACHED'), 0)::bigint AS input_tokens,
                   COALESCE(SUM(output_tokens) FILTER (WHERE status <> 'CACHED'), 0)::bigint AS output_tokens,
                   COALESCE(SUM(estimated_cost) FILTER (WHERE status <> 'CACHED'), 0)::numeric AS estimated_cost_usd,
                   AVG(latency_ms) FILTER (WHERE status <> 'CACHED' AND latency_ms IS NOT NULL)::numeric AS average_latency_ms,
                   MAX(occurred_at) FILTER (WHERE status <> 'CACHED') AS last_attempt_at
            FROM public.crystal_ball_ai_attempts
            WHERE occurred_at >= @window_start
            GROUP BY provider, model, ai_purpose
            ORDER BY provider, model, ai_purpose
            """;

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("window_start", windowStart.UtcDateTime);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<CrystalBallModelHealth>();

        while (await reader.ReadAsync(cancellationToken))
        {
            var purpose = reader.GetString(2);
            var model = reader.GetString(1);
            var attempts = reader.GetInt64(3);
            var fallbackAttempts = IsFallbackModel(purpose, model) ? attempts : 0;

            results.Add(new CrystalBallModelHealth(
                reader.GetString(0),
                model,
                purpose,
                attempts,
                reader.GetInt64(4),
                reader.GetInt64(5),
                reader.GetInt64(6),
                fallbackAttempts,
                reader.GetInt64(7),
                reader.GetInt64(8),
                reader.GetDecimal(9),
                reader.IsDBNull(10) ? null : reader.GetDecimal(10),
                reader.IsDBNull(11) ? null : ToUtcOffset(reader.GetDateTime(11))));
        }

        return results;
    }

    private static async Task<(string Status, DateTimeOffset OccurredAtUtc)?> LoadLatestAttemptAsync(
        NpgsqlConnection connection,
        string provider,
        DateTimeOffset windowStart,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT status, occurred_at
            FROM public.crystal_ball_ai_attempts
            WHERE provider = @provider AND occurred_at >= @window_start AND status <> 'CACHED'
            ORDER BY occurred_at DESC
            LIMIT 1
            """;

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("provider", provider);
        command.Parameters.AddWithValue("window_start", windowStart.UtcDateTime);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? (reader.GetString(0), ToUtcOffset(reader.GetDateTime(1)))
            : null;
    }

    private static async Task<(long ActiveJobs, long FailedJobs, long SchemaFailures, long TotalAnalyses)> LoadJobHealthAsync(
        NpgsqlConnection connection,
        DateTimeOffset windowStart,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*) FILTER (WHERE status NOT IN (
                       'COMPLETED', 'PARTIALLY_COMPLETED', 'FAILED_VALIDATION',
                       'FAILED_AI_PROVIDER_UNAVAILABLE', 'FAILED_AI_OUTPUT_INVALID',
                       'FAILED_DATABASE_UNAVAILABLE', 'FAILED_EXTERNAL_DATA_UNAVAILABLE',
                       'FAILED_BUDGET_EXCEEDED', 'FAILED_RATE_LIMITED', 'CANCELLED_BY_USER'))::bigint AS active_jobs,
                   COUNT(*) FILTER (WHERE status LIKE 'FAILED_%')::bigint AS failed_jobs,
                   COUNT(*) FILTER (WHERE status = 'FAILED_AI_OUTPUT_INVALID')::bigint AS schema_failures,
                   COUNT(*)::bigint AS total_analyses
            FROM public.crystal_ball_analyses
            WHERE created_at >= @window_start OR status NOT IN (
                       'COMPLETED', 'PARTIALLY_COMPLETED', 'FAILED_VALIDATION',
                       'FAILED_AI_PROVIDER_UNAVAILABLE', 'FAILED_AI_OUTPUT_INVALID',
                       'FAILED_DATABASE_UNAVAILABLE', 'FAILED_EXTERNAL_DATA_UNAVAILABLE',
                       'FAILED_BUDGET_EXCEEDED', 'FAILED_RATE_LIMITED', 'CANCELLED_BY_USER')
            """;

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("window_start", windowStart.UtcDateTime);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return (0, 0, 0, 0);
        }

        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3));
    }

    private static async Task<IReadOnlyList<CrystalBallRecentFailure>> LoadRecentFailuresAsync(
        NpgsqlConnection connection,
        DateTimeOffset windowStart,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT analysis_id, provider, model, ai_purpose, error_code, occurred_at
            FROM public.crystal_ball_ai_attempts
            WHERE occurred_at >= @window_start AND status NOT IN ('SUCCEEDED', 'CACHED')
            ORDER BY occurred_at DESC
            LIMIT 10
            """;

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("window_start", windowStart.UtcDateTime);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<CrystalBallRecentFailure>();

        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new CrystalBallRecentFailure(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                ToUtcOffset(reader.GetDateTime(5))));
        }

        return results;
    }

    private bool IsFallbackModel(string purpose, string model) =>
        aiOptions.Value.ModelRouting.TryGetValue(purpose, out var routing) &&
        !string.IsNullOrWhiteSpace(routing.Primary) &&
        !string.Equals(model, routing.Primary, StringComparison.OrdinalIgnoreCase);

    private static DateTimeOffset ToUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}