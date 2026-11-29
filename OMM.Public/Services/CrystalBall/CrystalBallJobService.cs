using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OMM.Public.Data;
using OMM.Shared.CrystalBall;

namespace OMM.Public.Services.CrystalBall;

/// <summary>
/// Manages Crystal Ball analysis job lifecycle, idempotency, and member-isolated persistence.
/// </summary>
public sealed class CrystalBallJobService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    ILogger<CrystalBallJobService> logger) : ICrystalBallJobService
{
    private static readonly HashSet<CrystalBallJobStatus> TerminalStatuses =
    [
        CrystalBallJobStatus.COMPLETED,
        CrystalBallJobStatus.PARTIALLY_COMPLETED,
        CrystalBallJobStatus.FAILED_VALIDATION,
        CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE,
        CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID,
        CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE,
        CrystalBallJobStatus.FAILED_EXTERNAL_DATA_UNAVAILABLE,
        CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED,
        CrystalBallJobStatus.FAILED_RATE_LIMITED,
        CrystalBallJobStatus.CANCELLED_BY_USER
    ];

    public async Task<CreateCrystalBallJobResult> CreateOrGetExistingAsync(
        CreateCrystalBallJobRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.MemberId))
            throw new ArgumentException("MemberId is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.QuestionText))
            throw new ArgumentException("QuestionText is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            throw new ArgumentException("IdempotencyKey is required.", nameof(request));

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await db.CrystalBallAnalyses
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a => a.MemberId == request.MemberId && a.IdempotencyKey == request.IdempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            return new CreateCrystalBallJobResult(existing, WasExistingIdempotentHit: true);
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new CrystalBallAnalysis
        {
            AnalysisId = Guid.NewGuid(),
            MemberId = request.MemberId.Trim(),
            QuestionText = request.QuestionText.Trim(),
            PrimaryIntent = "UNKNOWN",
            FinancialRelevance = "UNKNOWN",
            Status = CrystalBallJobStatus.QUEUED,
            Language = string.IsNullOrWhiteSpace(request.Language) ? "en" : request.Language.Trim(),
            IdempotencyKey = request.IdempotencyKey.Trim(),
            ParentAnalysisId = request.ParentAnalysisId,
            PortfolioAnalysisOptIn = request.PortfolioAnalysisOptIn,
            MemberAiProcessingConsent = request.MemberAiProcessingConsent,
            PromptVersion = request.PromptVersion,
            SchemaVersion = request.SchemaVersion,
            CreatedAt = now
        };

        db.CrystalBallAnalyses.Add(entity);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new CreateCrystalBallJobResult(entity, WasExistingIdempotentHit: false);
        }
        catch (DbUpdateException ex)
        {
            // Handle concurrent duplicate submission hitting ux_cb_analyses_idempotency
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(ex,
                    "Concurrent idempotent submission detected for member {MemberId}, key {IdempotencyKey}.",
                    request.MemberId, request.IdempotencyKey);
            }

            var winner = await db.CrystalBallAnalyses
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.MemberId == request.MemberId && a.IdempotencyKey == request.IdempotencyKey,
                    cancellationToken);

            if (winner is not null)
            {
                return new CreateCrystalBallJobResult(winner, WasExistingIdempotentHit: true);
            }

            throw;
        }
    }

    public async Task<CrystalBallAnalysis?> GetByIdAsync(
        Guid analysisId,
        string memberId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(memberId)) return null;

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var analysis = await db.CrystalBallAnalyses
            .AsNoTracking()
            .AsSplitQuery()
            .Include(a => a.Scenarios)
                .ThenInclude(s => s.Nodes)
            .Include(a => a.Scenarios)
                .ThenInclude(s => s.Edges)
            .Include(a => a.Scenarios)
                .ThenInclude(s => s.SectorImpacts)
            .Include(a => a.Scenarios)
                .ThenInclude(s => s.PortfolioImpacts)
            .Include(a => a.Scenarios)
                .ThenInclude(s => s.Recommendations)
            .Include(a => a.Sources)
            .Include(a => a.HistoricalEventReferences)
            .FirstOrDefaultAsync(a => a.AnalysisId == analysisId && a.MemberId == memberId, cancellationToken);

        if (analysis is null)
        {
            return null;
        }

        var sectorIds = analysis.Scenarios
            .SelectMany(scenario =>
                scenario.SectorImpacts.Select(impact => (int?)impact.OmmSectorId)
                    .Concat(scenario.PortfolioImpacts.Select(impact => impact.OmmSectorId)))
            .Where(sectorId => sectorId.HasValue)
            .Select(sectorId => sectorId!.Value)
            .Distinct()
            .ToArray();
        if (sectorIds.Length > 0)
        {
            var sectorNames = await db.Sectors
                .AsNoTracking()
                .Where(sector => sectorIds.Contains(sector.Id))
                .ToDictionaryAsync(sector => sector.Id, sector => sector.SectorName_EN, cancellationToken);

            foreach (var impact in analysis.Scenarios.SelectMany(scenario => scenario.SectorImpacts))
            {
                if (sectorNames.TryGetValue(impact.OmmSectorId, out var sectorName))
                {
                    impact.SectorNameEn = sectorName;
                }
            }

            foreach (var impact in analysis.Scenarios.SelectMany(scenario => scenario.PortfolioImpacts))
            {
                if (impact.OmmSectorId is { } sectorId && sectorNames.TryGetValue(sectorId, out var sectorName))
                {
                    impact.SectorNameEn = sectorName;
                }
            }
        }

        return analysis;
    }

    public async Task<IReadOnlyList<CrystalBallAnalysis>> GetHistoryAsync(
        string memberId,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(memberId)) return [];

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.CrystalBallAnalyses
            .AsNoTracking()
            .Where(a => a.MemberId == memberId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TransitionStatusAsync(
        Guid analysisId,
        string memberId,
        CrystalBallJobStatus newStatus,
        string? stageKey = null,
        CrystalBallStageState? stageState = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.CrystalBallAnalyses
            .FirstOrDefaultAsync(a => a.AnalysisId == analysisId && a.MemberId == memberId, cancellationToken);

        if (entity is null || TerminalStatuses.Contains(entity.Status))
        {
            return false;
        }

        entity.Status = newStatus;

        if (!string.IsNullOrWhiteSpace(stageKey) && stageState.HasValue)
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(entity.StageStatesJson)
                       ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            dict[stageKey.Trim()] = stageState.Value.ToString();
            entity.StageStatesJson = JsonSerializer.Serialize(dict);
        }

        if (TerminalStatuses.Contains(newStatus))
        {
            entity.CompletedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<bool> CancelAsync(
        Guid analysisId,
        string memberId,
        CancellationToken cancellationToken = default) =>
        TransitionStatusAsync(
            analysisId,
            memberId,
            CrystalBallJobStatus.CANCELLED_BY_USER,
            cancellationToken: cancellationToken);
}
