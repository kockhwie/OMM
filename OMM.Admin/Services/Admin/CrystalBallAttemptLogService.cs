using Npgsql;
using NpgsqlTypes;

namespace OMM.Admin.Services.Admin;

public sealed record CrystalBallFailedJobSummary(
    Guid AnalysisId,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LatestFailureAtUtc,
    long AttemptCount,
    long FailedAttemptCount);

public sealed record CrystalBallAttemptLogEntry(
    DateTimeOffset OccurredAtUtc,
    string Purpose,
    string Provider,
    string Model,
    int AttemptNumber,
    string Status,
    string? ErrorCode,
    int? LatencyMilliseconds,
    int InputTokens,
    int OutputTokens,
    decimal EstimatedCostUsd,
    string PromptVersion,
    string SchemaVersion,
    bool Retryable,
    bool FallbackUsed);

public interface ICrystalBallAttemptLogService
{
    Task<IReadOnlyList<CrystalBallFailedJobSummary>> SearchFailedJobsAsync(
        string? searchText,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrystalBallAttemptLogEntry>> GetAttemptHistoryAsync(
        Guid analysisId,
        CancellationToken cancellationToken = default);
}

public sealed class CrystalBallAttemptLogService(
    NpgsqlDataSource dataSource,
    TimeProvider timeProvider) : ICrystalBallAttemptLogService
{
    private static readonly TimeSpan SearchWindow = TimeSpan.FromDays(30);
    private const int ResultLimit = 100;
    private const int MaximumSearchLength = 100;

    public async Task<IReadOnlyList<CrystalBallFailedJobSummary>> SearchFailedJobsAsync(
        string? searchText,
        CancellationToken cancellationToken = default)
    {
        var normalizedSearch = NormalizeSearch(searchText);
        var searchPattern = normalizedSearch is null ? null : $"%{normalizedSearch}%";
        var windowStart = timeProvider.GetUtcNow().Subtract(SearchWindow).UtcDateTime;

        const string sql = """
            WITH failed_analyses AS (
                SELECT analysis.analysis_id, analysis.status, analysis.created_at
                FROM public.crystal_ball_analyses AS analysis
                WHERE analysis.created_at >= @window_start
                  AND (
                      analysis.status LIKE 'FAILED_%'
                      OR EXISTS (
                          SELECT 1
                          FROM public.crystal_ball_ai_attempts AS failed_attempt
                          WHERE failed_attempt.analysis_id = analysis.analysis_id
                            AND failed_attempt.status NOT IN ('SUCCEEDED', 'CACHED')))
                  AND (
                      @search_pattern IS NULL
                      OR analysis.analysis_id::text ILIKE @search_pattern
                      OR analysis.status ILIKE @search_pattern
                      OR EXISTS (
                          SELECT 1
                          FROM public.crystal_ball_ai_attempts AS search_attempt
                          WHERE search_attempt.analysis_id = analysis.analysis_id
                            AND (search_attempt.error_code ILIKE @search_pattern
                              OR search_attempt.provider ILIKE @search_pattern
                              OR search_attempt.model ILIKE @search_pattern
                              OR search_attempt.ai_purpose ILIKE @search_pattern)))
            )
            SELECT failed.analysis_id,
                   failed.status,
                   failed.created_at,
                   MAX(attempt.occurred_at) FILTER (
                       WHERE attempt.status NOT IN ('SUCCEEDED', 'CACHED')) AS latest_failure_at,
                   COUNT(attempt.attempt_id)::bigint AS attempt_count,
                   COUNT(attempt.attempt_id) FILTER (
                       WHERE attempt.status NOT IN ('SUCCEEDED', 'CACHED'))::bigint AS failed_attempt_count
            FROM failed_analyses AS failed
            LEFT JOIN public.crystal_ball_ai_attempts AS attempt
                ON attempt.analysis_id = failed.analysis_id
            GROUP BY failed.analysis_id, failed.status, failed.created_at
            ORDER BY COALESCE(
                MAX(attempt.occurred_at) FILTER (
                    WHERE attempt.status NOT IN ('SUCCEEDED', 'CACHED')),
                failed.created_at) DESC
            LIMIT @result_limit
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("window_start", windowStart);
        command.Parameters.Add(new NpgsqlParameter("search_pattern", NpgsqlDbType.Text)
        {
            Value = searchPattern is null ? DBNull.Value : searchPattern
        });
        command.Parameters.AddWithValue("result_limit", ResultLimit);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<CrystalBallFailedJobSummary>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new CrystalBallFailedJobSummary(
                reader.GetGuid(0),
                reader.GetString(1),
                ToUtcOffset(reader.GetDateTime(2)),
                reader.IsDBNull(3) ? null : ToUtcOffset(reader.GetDateTime(3)),
                reader.GetInt64(4),
                reader.GetInt64(5)));
        }

        return results;
    }

    public async Task<IReadOnlyList<CrystalBallAttemptLogEntry>> GetAttemptHistoryAsync(
        Guid analysisId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT occurred_at,
                   ai_purpose,
                   provider,
                   model,
                   attempt_number,
                   status,
                   error_code,
                   latency_ms,
                   input_tokens,
                   output_tokens,
                   estimated_cost,
                   prompt_version,
                   schema_version,
                   retryable,
                   fallback_used
            FROM public.crystal_ball_ai_attempts
            WHERE analysis_id = @analysis_id
            ORDER BY occurred_at, attempt_number, attempt_id
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("analysis_id", analysisId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<CrystalBallAttemptLogEntry>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new CrystalBallAttemptLogEntry(
                ToUtcOffset(reader.GetDateTime(0)),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4),
                reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7),
                reader.GetInt32(8),
                reader.GetInt32(9),
                reader.GetDecimal(10),
                reader.GetString(11),
                reader.GetString(12),
                reader.GetBoolean(13),
                reader.GetBoolean(14)));
        }

        return results;
    }

    private static string? NormalizeSearch(string? searchText)
    {
        var trimmed = searchText?.Trim();
        return string.IsNullOrEmpty(trimmed)
            ? null
            : trimmed[..Math.Min(trimmed.Length, MaximumSearchLength)];
    }

    private static DateTimeOffset ToUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
