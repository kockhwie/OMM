using System.Security.Claims;
using System.Security.Cryptography;
using System.Data.Common;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OMM.Public.Data;
using OMM.Shared.CrystalBall;
using OMM.Shared.Subscription;

namespace OMM.Public.Services.CrystalBall;

/// <summary>
/// Runs the member-authorised three-call Crystal Ball pipeline and atomically persists each result graph.
/// </summary>
public sealed class CrystalBallOrchestrationService(
    AuthenticationStateProvider authenticationStateProvider,
    IHttpContextAccessor httpContextAccessor,
    ISubscriptionEntitlementService entitlementService,
    ICrystalBallJobService jobService,
    ICrystalBallRetrievalService retrievalService,
    IQuestionUnderstandingService questionUnderstandingService,
    IScenarioAnalysisService scenarioAnalysisService,
    IPortfolioPlaybookService portfolioPlaybookService,
    IAiProvider aiProvider,
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IOptions<CrystalBallQuotaOptions> quotaOptions,
    IOptions<CrystalBallAiOptions> aiOptions,
    IOptionsMonitor<CrystalBallFeatureOptions> featureOptions,
    TimeProvider timeProvider,
    ILogger<CrystalBallOrchestrationService> logger) : ICrystalBallOrchestrationService
{
    private const int MaximumQuestionLength = 1000;
    private const int MaximumClarificationLength = 500;
    private const string DatabaseUnavailableMessage = "OMM is temporarily unable to access your account information. Please try again later.";
    private const string ProviderUnavailableMessage = "Crystal Ball is temporarily unavailable because the AI service could not be reached. Please try again later.";
    private const string InvalidOutputMessage = "We could not complete a reliable analysis for this question. Please try again.";
    private const string PartialResultMessage = "Scenario analysis is available, but portfolio impact could not be completed. Please try again later.";
    private const string DailyProviderSpendCapMessage = "OMM's shared daily AI service budget has been reached. This is separate from your personal analysis allowance. Please try again after the daily reset.";
    private const string SpendConfigurationMessage = "Crystal Ball is temporarily unavailable because its service budget settings need review. Please contact support.";
    private const string FeatureDisabledMessage = "Crystal Ball is temporarily unavailable. Please try again later.";
    private const long DailySpendReservationLockId = 4_832_910_602_603L;
    private const int MemberConcurrencyLockNamespace = 1_608_041_654;
    private static readonly TimeSpan SpendReservationLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ActiveAnalysisLeaseLifetime = TimeSpan.FromMinutes(45);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OrchestratorResult> RunAnalysisAsync(
        OrchestratorRequest request,
        IProgress<OrchestratorProgressUpdate>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!featureOptions.CurrentValue.IsEnabled)
        {
            return FeatureDisabled();
        }

        var (memberId, authFailure) = await GetAuthenticatedMemberAsync();
        if (authFailure is not null)
        {
            return authFailure;
        }

        if (!request.MemberAiProcessingConsent)
        {
            return Rejected("AI processing consent is required before analysing a question.");
        }

        if (string.IsNullOrWhiteSpace(request.QuestionText) || request.QuestionText.Length > MaximumQuestionLength)
        {
            return Rejected($"Enter a question between 1 and {MaximumQuestionLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 80)
        {
            return Rejected("A valid request key is required. Please submit the question again.");
        }

        if (request.ParentAnalysisId is Guid parentId)
        {
            CrystalBallAnalysis? parent;
            try
            {
                parent = await jobService.GetByIdAsync(parentId, memberId!, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (IsDatabaseException(ex))
            {
                logger.LogCritical(ex,
                    "Crystal Ball could not validate the parent analysis {AnalysisId} for member {MemberId}.",
                    parentId, memberId);
                return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
            }

            if (parent is null)
            {
                return Rejected("The parent analysis was not found for your account.");
            }
        }

        return await RunForMemberAsync(request, memberId!, request.ParentAnalysisId, ct, progress);
    }

    public async Task<OrchestratorResult> SubmitClarificationAsync(
        Guid parentAnalysisId,
        string clarificationText,
        IProgress<OrchestratorProgressUpdate>? progress = null,
        CancellationToken ct = default)
    {
        if (!featureOptions.CurrentValue.IsEnabled)
        {
            return FeatureDisabled();
        }

        var (memberId, authFailure) = await GetAuthenticatedMemberAsync();
        if (authFailure is not null)
        {
            return authFailure;
        }

        if (string.IsNullOrWhiteSpace(clarificationText) || clarificationText.Length > MaximumClarificationLength)
        {
            return Rejected($"Enter a clarification between 1 and {MaximumClarificationLength} characters.");
        }

        try
        {
            var parent = await jobService.GetByIdAsync(parentAnalysisId, memberId!, ct);
            if (parent is null || parent.Status != CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION ||
                !parent.MemberAiProcessingConsent)
            {
                return Rejected("This analysis is not awaiting a clarification from your account.");
            }

            var normalizedText = clarificationText.Trim();
            var idempotencyKey = CreateClarificationKey(parentAnalysisId, normalizedText);

            await using (var db = await dbContextFactory.CreateDbContextAsync(ct))
            {
                var existingChild = await db.CrystalBallAnalyses
                    .AsNoTracking()
                    .Where(a => a.MemberId == memberId && a.ParentAnalysisId == parentAnalysisId)
                    .OrderBy(a => a.CreatedAt)
                    .FirstOrDefaultAsync(ct);

                if (existingChild is not null)
                {
                    if (existingChild.IdempotencyKey == idempotencyKey)
                    {
                        return await GetResultForExistingAsync(existingChild, memberId!, ct);
                    }

                    return Rejected("This analysis has already used its one clarification round.");
                }
            }

            var clarificationPrefix = "\n\nMember clarification: ";
            var availableParentLength = Math.Max(0, MaximumQuestionLength - clarificationPrefix.Length - normalizedText.Length);
            var parentQuestion = parent.QuestionText.Trim();
            if (parentQuestion.Length > availableParentLength)
            {
                parentQuestion = parentQuestion[..availableParentLength];
            }

            var combinedQuestion = $"{parentQuestion}{clarificationPrefix}{normalizedText}";

            var request = new OrchestratorRequest(
                combinedQuestion,
                idempotencyKey,
                parent.PortfolioAnalysisOptIn,
                parent.MemberAiProcessingConsent,
                parent.Language);

            return await RunForMemberAsync(request, memberId!, parentAnalysisId, ct, progress);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (IsDatabaseException(ex))
        {
            logger.LogError(ex, "Crystal Ball clarification could not load database state for analysis {AnalysisId}.", parentAnalysisId);
            return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
        }
    }

    private async Task<OrchestratorResult> RunForMemberAsync(
        OrchestratorRequest request,
        string memberId,
        Guid? parentAnalysisId,
        CancellationToken ct,
        IProgress<OrchestratorProgressUpdate>? progress = null)
    {
        var startedAt = Stopwatch.GetTimestamp();
        using var activity = CrystalBallDiagnostics.ActivitySource.StartActivity("crystalball.analysis");
        activity?.SetTag("crystalball.analysis.kind", parentAnalysisId.HasValue ? "clarification" : "new");
        CrystalBallDiagnostics.RecordAnalysisStarted();

        try
        {
            var result = await RunForMemberCoreAsync(request, memberId, parentAnalysisId, ct, progress);
            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var status = result.Analysis?.Status.ToString() ?? (result.Succeeded ? "COMPLETED" : "REJECTED");
            var outcome = status switch
            {
                nameof(CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION) => "awaiting_clarification",
                nameof(CrystalBallJobStatus.COMPLETED) or nameof(CrystalBallJobStatus.PARTIALLY_COMPLETED) => "completed",
                _ when status.StartsWith("FAILED_", StringComparison.Ordinal) => "failed",
                _ => result.Succeeded ? "completed" : "rejected"
            };

            activity?.SetTag("crystalball.analysis.status", status);
            activity?.SetTag("crystalball.analysis.outcome", outcome);
            if (outcome == "failed")
            {
                activity?.SetStatus(ActivityStatusCode.Error);
                logger.LogWarning(
                    "Crystal Ball analysis finished with {AnalysisStatus} after {DurationMilliseconds} ms.",
                    status,
                    elapsed.TotalMilliseconds);
            }
            else
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Crystal Ball analysis finished with {AnalysisStatus} after {DurationMilliseconds} ms.",
                        status,
                        elapsed.TotalMilliseconds);
                }
            }

            CrystalBallDiagnostics.RecordAnalysisFinished(outcome, elapsed);
            return result;
        }
        catch (OperationCanceledException)
        {
            activity?.SetTag("crystalball.analysis.outcome", "cancelled");
            activity?.SetStatus(ActivityStatusCode.Error, "cancelled");
            CrystalBallDiagnostics.RecordAnalysisFinished("cancelled", Stopwatch.GetElapsedTime(startedAt));
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetTag("crystalball.analysis.outcome", "exception");
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            CrystalBallDiagnostics.RecordAnalysisFinished("exception", Stopwatch.GetElapsedTime(startedAt));
            logger.LogError(exception, "Crystal Ball analysis terminated with an unhandled exception.");
            throw;
        }
    }

    private async Task<OrchestratorResult> RunForMemberCoreAsync(
        OrchestratorRequest request,
        string memberId,
        Guid? parentAnalysisId,
        CancellationToken ct,
        IProgress<OrchestratorProgressUpdate>? progress = null)
    {
        CreateCrystalBallJobResult job;
        try
        {
            var entitlement = await entitlementService.GetEntitlementAsync(memberId, ct);
            if (entitlement.IsUnavailable || entitlement.IsStale)
            {
                logger.LogCritical(
                    "Crystal Ball access could not be verified for member {MemberId}; refusing analysis before AI processing.",
                    memberId);
                return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
            }

            if (entitlement.Tier != EntitlementTier.Pro || !entitlement.IsAdvisoryPermitted)
            {
                return Rejected("An active Pro subscription is required to use Crystal Ball.");
            }

            var runtimeMode = await entitlementService.EvaluateRuntimeModeAsync(
                memberId,
                SubscriptionConstants.PromptModes.Pro,
                ct);
            if (!runtimeMode.IsAdvisoryPermitted ||
                !string.Equals(runtimeMode.EffectiveMode, SubscriptionConstants.PromptModes.Pro, StringComparison.OrdinalIgnoreCase))
            {
                return Rejected("Your active subscription does not currently include Crystal Ball access.");
            }

            job = await jobService.CreateOrGetExistingAsync(
                new CreateCrystalBallJobRequest(
                    memberId,
                    request.QuestionText,
                    request.IdempotencyKey,
                    request.Language,
                    request.PortfolioAnalysisOptIn,
                    request.MemberAiProcessingConsent,
                    parentAnalysisId),
                ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (IsDatabaseException(ex))
        {
            logger.LogCritical(ex, "Crystal Ball could not load access state or create a job for member {MemberId}.", memberId);
            return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
        }

        if (job.WasExistingIdempotentHit)
        {
            try
            {
                return await GetResultForExistingAsync(job.Analysis, memberId, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (IsDatabaseException(ex))
            {
                logger.LogCritical(ex,
                    "Crystal Ball could not reload idempotent analysis {AnalysisId} for member {MemberId}.",
                    job.Analysis.AnalysisId, memberId);
                return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
            }
        }

        var analysisId = job.Analysis.AnalysisId;
        progress?.Report(new OrchestratorProgressUpdate(analysisId, job.Analysis.Status));
        var attempts = new List<CrystalBallAiAttempt>(3);
        Call1Output? call1 = null;
        CrystalBallRetrievalResult? retrieval = null;
        Call2Output? call2 = null;
        PortfolioPlaybookResult? call3 = null;
        var currentStage = CrystalBallJobStatus.VALIDATING_MEMBER;

        try
        {
            if (!await TryAcquireMemberConcurrencySlotAsync(analysisId, memberId, ct))
            {
                logger.LogWarning("Crystal Ball concurrency limit reached for member {MemberId}.", memberId);
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_RATE_LIMITED,
                    "Another Crystal Ball analysis is already running for your account. Please try again later.",
                    attempts,
                    null,
                    null,
                    null,
                    ct);
            }

            await TransitionAsync(analysisId, memberId, CrystalBallJobStatus.VALIDATING_MEMBER, ct, progress: progress);
            currentStage = CrystalBallJobStatus.CHECKING_BUDGET;
            await TransitionAsync(analysisId, memberId, currentStage, ct, progress: progress);

            var quotaLimitMessage = await GetQuotaLimitMessageAsync(memberId, ct);
            if (quotaLimitMessage is not null)
            {
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED,
                    quotaLimitMessage,
                    attempts,
                    null,
                    null,
                    null,
                    ct);
            }

            var spendReservationFailure = await TryReserveDailyProviderSpendAsync(analysisId, ct);
            if (spendReservationFailure is not null)
            {
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED,
                    spendReservationFailure,
                    attempts,
                    null,
                    null,
                    null,
                    ct);
            }

            currentStage = CrystalBallJobStatus.RETRIEVING_CONTEXT;
            await TransitionAsync(analysisId, memberId, currentStage, ct, progress: progress);
            var preflight = await retrievalService.RetrieveAsync(
                new CrystalBallRetrievalRequest(
                    memberId,
                    CreatePreflightQuestion(),
                    request.PortfolioAnalysisOptIn,
                    request.MemberAiProcessingConsent),
                ct);
            if (preflight.Sectors.Count == 0)
            {
                logger.LogCritical("Crystal Ball master sector taxonomy is empty; refusing to call AI for analysis {AnalysisId}.", analysisId);
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE,
                    DatabaseUnavailableMessage,
                    attempts,
                    null,
                    null,
                    null,
                    ct);
            }

            currentStage = CrystalBallJobStatus.INTERPRETING_QUESTION;
            await TransitionAsync(analysisId, memberId, currentStage, ct, progress: progress);
            var call1Result = await questionUnderstandingService.UnderstandAsync(
                request.QuestionText,
                analysisId.ToString("N"),
                cancellationToken: ct);
                attempts.Add(CreateAttempt(AiPurpose.QuestionUnderstanding, call1Result.AiResult));

            var call1BudgetMessage = GetAnalysisBudgetFailureMessage(attempts);
            if (call1BudgetMessage is not null)
            {
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED,
                    call1BudgetMessage,
                    attempts,
                    call1Result.Output,
                    null,
                    null,
                    ct);
            }

            var (validatedCall1, call1Errors) = Call1OutputValidator.ValidateAndParse(call1Result.AiResult.ContentJson);
            if (!call1Result.Succeeded || validatedCall1 is null)
            {
                LogValidationFailure(analysisId, "Call 1", call1Errors, call1Result.ValidationErrors);
                var outputInvalid = IsAiOutputFailure(call1Result.AiResult);
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    outputInvalid ? CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID : CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE,
                    outputInvalid ? InvalidOutputMessage : ProviderUnavailableMessage,
                    attempts,
                    validatedCall1,
                    null,
                    null,
                    ct);
            }

            call1 = validatedCall1;
            if (call1Result.ShouldAwaitClarification)
            {
                await SaveAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION,
                    call1,
                    null,
                    null,
                    null,
                    attempts,
                    new Dictionary<string, CrystalBallStageState>
                    {
                        ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE
                    },
                    ct);
                progress?.Report(new OrchestratorProgressUpdate(
                    analysisId,
                    CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION));

                var awaiting = await jobService.GetByIdAsync(analysisId, memberId, ct);
                return new OrchestratorResult(
                    false,
                    awaiting,
                    "Please answer one clarification question before analysis can continue.",
                    call1.ClarifyingQuestions);
            }

            currentStage = CrystalBallJobStatus.RETRIEVING_CONTEXT;
            await TransitionAsync(
                analysisId,
                memberId,
                currentStage,
                ct,
                "call1",
                CrystalBallStageState.STAGE_1_COMPLETE,
                progress);
            retrieval = await retrievalService.RetrieveAsync(
                new CrystalBallRetrievalRequest(
                    memberId,
                    call1,
                    request.PortfolioAnalysisOptIn,
                    request.MemberAiProcessingConsent),
                ct);

            currentStage = CrystalBallJobStatus.ANALYSING_SCENARIO;
            await TransitionAsync(analysisId, memberId, currentStage, ct, progress: progress);
            var call2Result = await scenarioAnalysisService.AnalyseScenarioAsync(
                request.QuestionText,
                call1,
                retrieval,
                analysisId.ToString("N"),
                cancellationToken: ct);
            attempts.Add(CreateAttempt(AiPurpose.ScenarioAnalysis, call2Result.AiResult));

            var call2BudgetMessage = GetAnalysisBudgetFailureMessage(attempts);
            if (call2BudgetMessage is not null)
            {
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED,
                    call2BudgetMessage,
                    attempts,
                    call1,
                    retrieval,
                    call2Result.Output,
                    ct,
                    new Dictionary<string, CrystalBallStageState>
                    {
                        ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE,
                        ["call2"] = CrystalBallStageState.STAGE_2_FAILED
                    });
            }

            var allowedSourceUrls = new HashSet<string>(StringComparer.Ordinal);
            var (validatedCall2, call2Errors) = Call2OutputValidator.ValidateAndParse(
                call2Result.AiResult.ContentJson,
                call1,
                retrieval.Sectors,
                allowedSourceUrls);
            if (!call2Result.Succeeded || validatedCall2 is null)
            {
                LogValidationFailure(analysisId, "Call 2", call2Errors, call2Result.ValidationErrors);
                var outputInvalid = IsAiOutputFailure(call2Result.AiResult);
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    outputInvalid ? CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID : CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE,
                    outputInvalid ? InvalidOutputMessage : ProviderUnavailableMessage,
                    attempts,
                    call1,
                    retrieval,
                    null,
                    ct,
                    new Dictionary<string, CrystalBallStageState>
                    {
                        ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE,
                        ["call2"] = CrystalBallStageState.STAGE_2_FAILED
                    });
            }

            call2 = validatedCall2;
            if (call2.TransmissionGraph.Nodes
                .Select(node => node.NodeId)
                .Distinct(StringComparer.Ordinal)
                .Count() != call2.TransmissionGraph.Nodes.Count)
            {
                logger.LogWarning("Crystal Ball Call 2 returned duplicate graph node identifiers for analysis {AnalysisId}.", analysisId);
                return await FailAnalysisAsync(
                    analysisId,
                    memberId,
                    CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID,
                    InvalidOutputMessage,
                    attempts,
                    call1,
                    retrieval,
                    null,
                    ct,
                    new Dictionary<string, CrystalBallStageState>
                    {
                        ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE,
                        ["call2"] = CrystalBallStageState.STAGE_2_FAILED
                    });
            }

            var hasPortfolio = request.PortfolioAnalysisOptIn &&
                               request.MemberAiProcessingConsent &&
                               retrieval.PortfolioSnapshot is { Holdings.Count: > 0 };

            if (hasPortfolio)
            {
                currentStage = CrystalBallJobStatus.ANALYSING_PORTFOLIO;
                await TransitionAsync(
                    analysisId,
                    memberId,
                    currentStage,
                    ct,
                    "call2",
                    CrystalBallStageState.STAGE_2_COMPLETE,
                    progress);
                call3 = await portfolioPlaybookService.AnalysePortfolioAsync(
                    call2,
                    retrieval.PortfolioSnapshot!,
                    analysisId.ToString("N"),
                    memberId: memberId,
                    cancellationToken: ct);
                attempts.Add(CreateAttempt(AiPurpose.PortfolioPlaybook, call3.AiResult));

                var call3BudgetMessage = GetAnalysisBudgetFailureMessage(attempts);
                if (call3BudgetMessage is not null)
                {
                    return await FailAnalysisAsync(
                        analysisId,
                        memberId,
                        CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED,
                        call3BudgetMessage,
                        attempts,
                        call1,
                        retrieval,
                        call2,
                        ct,
                        new Dictionary<string, CrystalBallStageState>
                        {
                            ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE,
                            ["call2"] = CrystalBallStageState.STAGE_2_COMPLETE,
                            ["call3"] = CrystalBallStageState.STAGE_3_FAILED
                        });
                }

                currentStage = CrystalBallJobStatus.VALIDATING_PORTFOLIO_RESULT;
                await TransitionAsync(analysisId, memberId, currentStage, ct, progress: progress);
                var (validatedCall3, call3Errors) = Call3OutputValidator.ValidateAndParse(
                    call3.AiResult.ContentJson,
                    retrieval.PortfolioSnapshot!);
                if (!call3.Succeeded || validatedCall3 is null)
                {
                    LogValidationFailure(analysisId, "Call 3", call3Errors, call3.ValidationErrors);
                    return await PersistCompletedAnalysisAsync(
                        analysisId,
                        memberId,
                        CrystalBallJobStatus.PARTIALLY_COMPLETED,
                        call1,
                        retrieval,
                        call2,
                        null,
                        attempts,
                        new Dictionary<string, CrystalBallStageState>
                        {
                            ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE,
                            ["call2"] = CrystalBallStageState.STAGE_2_COMPLETE,
                            ["call3"] = CrystalBallStageState.STAGE_3_FAILED
                        },
                        PartialResultMessage,
                        ct);
                }

                call3 = call3 with
                {
                    Output = validatedCall3
                };
            }

            var finalStatus = hasPortfolio ? CrystalBallJobStatus.COMPLETED : CrystalBallJobStatus.PARTIALLY_COMPLETED;
            var stageStates = new Dictionary<string, CrystalBallStageState>
            {
                ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE,
                ["call2"] = CrystalBallStageState.STAGE_2_COMPLETE,
                ["call3"] = hasPortfolio ? CrystalBallStageState.STAGE_3_COMPLETE : CrystalBallStageState.STAGE_3_SKIPPED
            };
            var partialResultMessage = !request.PortfolioAnalysisOptIn
                ? "Portfolio analysis was not requested. Select 'Include a minimised view of my OMM portfolio' when submitting to include it."
                : !request.MemberAiProcessingConsent
                    ? "Portfolio analysis was skipped because AI processing consent was not enabled."
                    : retrieval.PortfolioSnapshot is null
                        ? "Portfolio context was unavailable, so portfolio analysis was skipped."
                        : "No eligible OMM portfolio holdings were available, so portfolio analysis was skipped.";

            return await PersistCompletedAnalysisAsync(
                analysisId,
                memberId,
                finalStatus,
                call1,
                retrieval,
                call2,
                call3,
                attempts,
                stageStates,
                hasPortfolio ? null : partialResultMessage,
                ct);
        }
        catch (OperationCanceledException)
        {
            await MarkAnalysisCancelledAsync(analysisId, memberId);
            throw;
        }
        catch (Exception ex)
        {
            var failureStatus = IsDatabaseException(ex)
                ? CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE
                : currentStage switch
                {
                    CrystalBallJobStatus.VALIDATING_PORTFOLIO_RESULT => CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID,
                    CrystalBallJobStatus.INTERPRETING_QUESTION or CrystalBallJobStatus.ANALYSING_SCENARIO or CrystalBallJobStatus.ANALYSING_PORTFOLIO => CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE,
                    _ => CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE
                };
            var message = failureStatus switch
            {
                CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE => DatabaseUnavailableMessage,
                CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID => InvalidOutputMessage,
                _ => ProviderUnavailableMessage
            };

            if (failureStatus == CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE)
            {
                logger.LogCritical(ex,
                    "Crystal Ball analysis {AnalysisId} could not access or persist required database state during {Stage}.",
                    analysisId, currentStage);
            }
            else
            {
                logger.LogError(ex,
                    "Crystal Ball analysis {AnalysisId} failed during {Stage} with status {FailureStatus}.",
                    analysisId, currentStage, failureStatus);
            }

            return await FailAnalysisAsync(
                analysisId,
                memberId,
                failureStatus,
                message,
                attempts,
                call1,
                retrieval,
                null,
                ct,
                call1 is null ? null : new Dictionary<string, CrystalBallStageState>
                {
                    ["call1"] = CrystalBallStageState.STAGE_1_COMPLETE
                });
        }
    }

    private async Task<(string? MemberId, OrchestratorResult? Failure)> GetAuthenticatedMemberAsync()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            try
            {
                principal = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogCritical(ex, "Crystal Ball could not load authentication state; refusing analysis before AI processing.");
                return (null, FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage));
            }
        }

        var memberId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (principal.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(memberId))
        {
            return (null, Rejected("Sign in to use Crystal Ball."));
        }

        return (memberId, null);
    }

    private async Task<string?> GetQuotaLimitMessageAsync(string memberId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var malaysiaNow = now.ToOffset(TimeSpan.FromHours(8));
        var dayStart = new DateTimeOffset(malaysiaNow.Year, malaysiaNow.Month, malaysiaNow.Day, 0, 0, 0, TimeSpan.FromHours(8)).ToUniversalTime();
        var monthStart = new DateTimeOffset(malaysiaNow.Year, malaysiaNow.Month, 1, 0, 0, 0, TimeSpan.FromHours(8)).ToUniversalTime();
        if (quotaOptions.Value.AdminQuotaResetAtUtcByMemberId.TryGetValue(memberId, out var resetAt) && resetAt <= now)
        {
            dayStart = resetAt > dayStart ? resetAt : dayStart;
            monthStart = resetAt > monthStart ? resetAt : monthStart;
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "An operator-configured quota reset is active for Crystal Ball member {MemberId} at {ResetAtUtc}.",
                    memberId,
                    resetAt);
            }
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(ct);

        var successfulAnalyses = db.CrystalBallAnalyses.AsNoTracking()
            .Where(a => a.MemberId == memberId &&
                        (a.Status == CrystalBallJobStatus.COMPLETED || a.Status == CrystalBallJobStatus.PARTIALLY_COMPLETED) &&
                        a.CompletedAt != null);
        var dailyCount = await successfulAnalyses.CountAsync(a => a.CompletedAt >= dayStart && a.CompletedAt < now, ct);
        var monthlyCount = await successfulAnalyses.CountAsync(a => a.CompletedAt >= monthStart && a.CompletedAt < now, ct);
        var dailyLimit = Math.Max(0, quotaOptions.Value.DailyLimit);
        var monthlyLimit = Math.Max(0, quotaOptions.Value.MonthlyLimit);
        var reachedLimits = new List<string>(2);

        if (dailyCount >= dailyLimit)
        {
            reachedLimits.Add($"Daily allowance: {dailyCount} of {dailyLimit} successful analyses used today; it resets at midnight Malaysia time.");
        }

        if (monthlyCount >= monthlyLimit)
        {
            reachedLimits.Add($"Monthly allowance: {monthlyCount} of {monthlyLimit} successful analyses used this month; it resets on the first day of next month (Malaysia time).");
        }

        if (reachedLimits.Count == 0)
        {
            return null;
        }

        logger.LogWarning(
            "Crystal Ball member quota reached for {MemberId}: daily {DailyCount}/{DailyLimit}, monthly {MonthlyCount}/{MonthlyLimit}.",
            memberId,
            dailyCount,
            dailyLimit,
            monthlyCount,
            monthlyLimit);
        return $"You have reached your Crystal Ball usage limit. {string.Join(" ", reachedLimits)}";
    }

    private async Task MarkAnalysisCancelledAsync(Guid analysisId, string memberId)
    {
        try
        {
            await jobService.TransitionStatusAsync(
                analysisId,
                memberId,
                CrystalBallJobStatus.CANCELLED_BY_USER,
                cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Crystal Ball could not persist cancellation for analysis {AnalysisId}; its concurrency lease will expire after {LeaseLifetime}.",
                analysisId,
                ActiveAnalysisLeaseLifetime);
        }
    }

    private async Task<bool> TryAcquireMemberConcurrencySlotAsync(
        Guid analysisId,
        string memberId,
        CancellationToken ct)
    {
        var maximumConcurrent = Math.Clamp(quotaOptions.Value.MaxConcurrentAnalysesPerMember, 1, 10);
        var activeSince = timeProvider.GetUtcNow() - ActiveAnalysisLeaseLifetime;

        await using var strategyDb = await dbContextFactory.CreateDbContextAsync(ct);
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({MemberConcurrencyLockNamespace}, hashtext({memberId}))",
                ct);

            var activeCount = await db.CrystalBallAnalyses
                .CountAsync(analysis =>
                    analysis.MemberId == memberId &&
                    analysis.AnalysisId != analysisId &&
                    analysis.CompletedAt == null &&
                    analysis.CreatedAt >= activeSince &&
                    analysis.Status != CrystalBallJobStatus.QUEUED &&
                    analysis.Status != CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION,
                    ct);

            if (activeCount >= maximumConcurrent)
            {
                return false;
            }

            var current = await db.CrystalBallAnalyses
                .FirstAsync(analysis => analysis.AnalysisId == analysisId && analysis.MemberId == memberId, ct);
            current.Status = CrystalBallJobStatus.VALIDATING_MEMBER;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return true;
        });
    }

    private async Task<string?> TryReserveDailyProviderSpendAsync(Guid analysisId, CancellationToken ct)
    {
        var spendCap = quotaOptions.Value.DailyProviderSpendCapUsd;
        if (spendCap <= 0m)
        {
            return null;
        }

        var reservation = quotaOptions.Value.MaxSpendPerAnalysisUsd;
        if (reservation <= 0m || reservation > spendCap || !HasConfiguredModelPricing())
        {
            logger.LogCritical(
                "Crystal Ball daily spend cap is enabled but its per-analysis reservation or model pricing is invalid; refusing AI processing.");
            return SpendConfigurationMessage;
        }

        var now = timeProvider.GetUtcNow();
        var malaysiaNow = now.ToOffset(TimeSpan.FromHours(8));
        var dayStart = new DateTimeOffset(
            malaysiaNow.Year,
            malaysiaNow.Month,
            malaysiaNow.Day,
            0,
            0,
            0,
            TimeSpan.FromHours(8)).ToUniversalTime();
        var activeReservationCutoff = now - SpendReservationLifetime;

        await using var strategyDb = await dbContextFactory.CreateDbContextAsync(ct);
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({DailySpendReservationLockId})",
                ct);

            var committedAndReservedSpend = await db.CrystalBallAnalyses
                .AsNoTracking()
                .Where(analysis => analysis.AnalysisId != analysisId &&
                                   analysis.CreatedAt >= dayStart &&
                                   (analysis.CompletedAt != null ||
                                    analysis.Status == CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION ||
                                    analysis.CreatedAt >= activeReservationCutoff))
                .SumAsync(analysis => analysis.EstimatedCost, ct);

            if (committedAndReservedSpend + reservation > spendCap)
            {
                logger.LogWarning(
                    "Crystal Ball daily provider spend reservation reached the cap: current reservation total {ReservedSpendUsd} USD, requested {RequestedSpendUsd} USD, cap {SpendCapUsd} USD.",
                    committedAndReservedSpend,
                    reservation,
                    spendCap);
                return DailyProviderSpendCapMessage;
            }

            var analysisRecord = await db.CrystalBallAnalyses
                .FirstAsync(analysis => analysis.AnalysisId == analysisId, ct);
            analysisRecord.EstimatedCost = reservation;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return null;
        });
    }

    private bool HasConfiguredModelPricing()
    {
        var models = aiOptions.Value.ModelRouting.Values
            .SelectMany(route => route.Fallbacks.Append(route.Primary))
            .Where(model => !string.IsNullOrWhiteSpace(model))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var prices = aiOptions.Value.PricingPerMillionTokens;

        return models.Count > 0 && models.All(model =>
            prices.TryGetValue(model, out var price) && price.InputUsd > 0m && price.OutputUsd > 0m);
    }

    private bool IsAnalysisSpendBudgetExceeded(IReadOnlyList<CrystalBallAiAttempt> attempts)
    {
        var perAnalysisLimit = quotaOptions.Value.MaxSpendPerAnalysisUsd;
        if (quotaOptions.Value.DailyProviderSpendCapUsd <= 0m || perAnalysisLimit <= 0m)
        {
            return false;
        }

        var currentSpend = attempts.Sum(attempt => attempt.EstimatedCost);
        if (currentSpend <= perAnalysisLimit)
        {
            return false;
        }

        logger.LogWarning(
            "Crystal Ball per-analysis spend reservation reached at {EstimatedSpendUsd} USD (limit {SpendLimitUsd} USD).",
            currentSpend,
            perAnalysisLimit);
        return true;
    }

    private string? GetAnalysisBudgetFailureMessage(IReadOnlyList<CrystalBallAiAttempt> attempts)
    {
        var tokenLimit = quotaOptions.Value.MaxTokensPerAnalysis;
        var usedTokens = attempts.Sum(attempt => (long)attempt.InputTokens + attempt.OutputTokens);
        if (tokenLimit > 0 && usedTokens >= tokenLimit)
        {
            logger.LogWarning(
                "Crystal Ball analysis token budget reached at {UsedTokens} tokens (limit {TokenLimit}).",
                usedTokens,
                tokenLimit);
            return $"This analysis used {usedTokens:N0} tokens and reached its per-analysis limit of {tokenLimit:N0}. Try a narrower question or turn off portfolio analysis and submit again.";
        }

        if (!IsAnalysisSpendBudgetExceeded(attempts))
        {
            return null;
        }

        var spendLimit = quotaOptions.Value.MaxSpendPerAnalysisUsd;
        var currentSpend = attempts.Sum(attempt => attempt.EstimatedCost);
        return $"This analysis reached its configured per-analysis AI service-cost limit (USD {currentSpend:0.0000} estimated against USD {spendLimit:0.0000}). Try a narrower question or turn off portfolio analysis and submit again.";
    }

    private async Task TransitionAsync(
        Guid analysisId,
        string memberId,
        CrystalBallJobStatus status,
        CancellationToken ct,
        string? stageKey = null,
        CrystalBallStageState? stageState = null,
        IProgress<OrchestratorProgressUpdate>? progress = null)
    {
        var transitioned = await jobService.TransitionStatusAsync(
            analysisId,
            memberId,
            status,
            stageKey,
            stageState,
            ct);
        if (!transitioned)
        {
            throw new InvalidOperationException($"Crystal Ball job {analysisId} could not transition to {status}.");
        }

        progress?.Report(new OrchestratorProgressUpdate(analysisId, status, stageKey));
    }

    private async Task<OrchestratorResult> FailAnalysisAsync(
        Guid analysisId,
        string memberId,
        CrystalBallJobStatus status,
        string message,
        IReadOnlyList<CrystalBallAiAttempt> attempts,
        Call1Output? call1,
        CrystalBallRetrievalResult? retrieval,
        Call2Output? call2,
        CancellationToken ct,
        IReadOnlyDictionary<string, CrystalBallStageState>? stageStates = null)
    {
        try
        {
            await SaveAnalysisAsync(
                analysisId,
                memberId,
                status,
                call1,
                retrieval,
                call2,
                null,
                attempts,
                stageStates,
                ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogError(ex,
                "A concurrent database update prevented full failure details from being saved for Crystal Ball analysis {AnalysisId}; attempting to persist its terminal status.",
                analysisId);
            try
            {
                var transitioned = await jobService.TransitionStatusAsync(
                    analysisId,
                    memberId,
                    status,
                    cancellationToken: ct);
                var persistedAnalysis = await jobService.GetByIdAsync(analysisId, memberId, ct);
                if (persistedAnalysis is not null)
                {
                    if (transitioned)
                    {
                        logger.LogWarning(
                            "Persisted failure status {FailureStatus} for Crystal Ball analysis {AnalysisId}; detailed failure metadata may be incomplete.",
                            status,
                            analysisId);
                        return new OrchestratorResult(false, persistedAnalysis, message, []);
                    }

                    return await GetResultForExistingAsync(persistedAnalysis, memberId, ct);
                }
            }
            catch (Exception recoveryException) when (IsDatabaseException(recoveryException))
            {
                logger.LogCritical(recoveryException,
                    "Could not recover failure status {FailureStatus} for Crystal Ball analysis {AnalysisId} after a concurrency conflict.",
                    status,
                    analysisId);
            }

            return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
        }
        catch (Exception ex) when (IsDatabaseException(ex))
        {
            logger.LogCritical(ex,
                "Could not persist failure state {FailureStatus} for Crystal Ball analysis {AnalysisId}.",
                status, analysisId);
            return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
        }

        try
        {
            var analysis = await jobService.GetByIdAsync(analysisId, memberId, ct);
            return new OrchestratorResult(false, analysis, message, []);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (IsDatabaseException(ex))
        {
            logger.LogCritical(ex, "Could not reload failed Crystal Ball analysis {AnalysisId}.", analysisId);
            return FailedWithoutAnalysis(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, DatabaseUnavailableMessage);
        }
    }

    private async Task<OrchestratorResult> PersistCompletedAnalysisAsync(
        Guid analysisId,
        string memberId,
        CrystalBallJobStatus status,
        Call1Output call1,
        CrystalBallRetrievalResult retrieval,
        Call2Output call2,
        PortfolioPlaybookResult? call3,
        IReadOnlyList<CrystalBallAiAttempt> attempts,
        IReadOnlyDictionary<string, CrystalBallStageState> stageStates,
        string? message,
        CancellationToken ct)
    {
        try
        {
            await SaveAnalysisAsync(
                analysisId,
                memberId,
                status,
                call1,
                retrieval,
                call2,
                call3,
                attempts,
                stageStates,
                ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(
                ex,
                "A concurrent database update interrupted persistence for Crystal Ball analysis {AnalysisId}; affected entities: {Entities}.",
                analysisId,
                string.Join(", ", ex.Entries.Select(entry => $"{entry.Metadata.ClrType.Name}:{entry.State}")));

            var currentAnalysis = await jobService.GetByIdAsync(analysisId, memberId, ct);
            if (currentAnalysis is null)
            {
                throw;
            }

            if (currentAnalysis.Status == status && currentAnalysis.Scenarios.Count > 0)
            {
                return new OrchestratorResult(
                    status is CrystalBallJobStatus.COMPLETED or CrystalBallJobStatus.PARTIALLY_COMPLETED,
                    currentAnalysis,
                    message,
                    []);
            }

            if (IsTerminal(currentAnalysis.Status))
            {
                return new OrchestratorResult(
                    false,
                    currentAnalysis,
                    "This analysis changed state while its results were being saved. Please review its current status before retrying.",
                    []);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Retrying result persistence once for non-terminal Crystal Ball analysis {AnalysisId} after a concurrency conflict.",
                    analysisId);
            }
            await SaveAnalysisAsync(
                analysisId,
                memberId,
                status,
                call1,
                retrieval,
                call2,
                call3,
                attempts,
                stageStates,
                ct);
        }

        var analysis = await jobService.GetByIdAsync(analysisId, memberId, ct);
        return new OrchestratorResult(
            status is CrystalBallJobStatus.COMPLETED or CrystalBallJobStatus.PARTIALLY_COMPLETED,
            analysis,
            message,
            []);
    }

    private async Task SaveAnalysisAsync(
        Guid analysisId,
        string memberId,
        CrystalBallJobStatus status,
        Call1Output? call1,
        CrystalBallRetrievalResult? retrieval,
        Call2Output? call2,
        PortfolioPlaybookResult? call3,
        IReadOnlyList<CrystalBallAiAttempt> attempts,
        IReadOnlyDictionary<string, CrystalBallStageState>? stageStates,
        CancellationToken ct)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        var analysis = await db.CrystalBallAnalyses
            .FirstOrDefaultAsync(a => a.AnalysisId == analysisId && a.MemberId == memberId, ct)
            ?? throw new InvalidOperationException($"Crystal Ball analysis {analysisId} was not found for its member.");

        if (call1 is not null)
        {
            analysis.PrimaryIntent = call1.PrimaryIntent;
            analysis.SecondaryIntentsJson = JsonSerializer.Serialize(call1.SecondaryIntents, JsonOptions);
            analysis.ClaimStatus = call1.ClaimStatus;
            analysis.FinancialRelevance = call1.FinancialRelevance;
            analysis.NormalizedQuestion = NormalizeQuestion(analysis.QuestionText);
            analysis.TimeFramingJson = JsonSerializer.Serialize(call1.TimeFraming, JsonOptions);
        }

        if (retrieval is not null)
        {
            analysis.SectorTaxonomyVersion = retrieval.SectorTaxonomyVersion;
            analysis.PortfolioSnapshotId = retrieval.PortfolioSnapshot?.SnapshotId;
            analysis.PortfolioSnapshotVersion = retrieval.PortfolioSnapshot?.SnapshotVersion;
            analysis.PortfolioSnapshotCapturedAt = retrieval.PortfolioSnapshot?.CapturedAt;
            analysis.DenominatorBasis = retrieval.PortfolioSnapshot?.DenominatorBasis;
        }

        MergeStageStates(analysis, stageStates);
        analysis.Status = status;
        analysis.CompletedAt = IsTerminal(status) ? timeProvider.GetUtcNow() : null;

        foreach (var attempt in attempts)
        {
            db.CrystalBallAiAttempts.Add(CopyAttemptForPersistence(attempt, analysisId));
        }

        analysis.EstimatedCost = Math.Round(attempts.Sum(attempt => attempt.EstimatedCost), 6, MidpointRounding.AwayFromZero);
        if (attempts.Count > 0)
        {
            analysis.InputTokens = attempts.Sum(a => a.InputTokens);
            analysis.OutputTokens = attempts.Sum(a => a.OutputTokens);
            var lastAttempt = attempts[attempts.Count - 1];
            analysis.ModelUsed = lastAttempt.Model;
            analysis.ProviderUsed = lastAttempt.Provider;
            analysis.FallbackUsed = attempts.Any(a => a.FallbackUsed);
            analysis.PromptVersion = lastAttempt.PromptVersion;
            analysis.SchemaVersion = lastAttempt.SchemaVersion;
        }

        if (call2 is not null && retrieval is not null)
        {
            var scenario = CreateScenario(db, analysis, call2, retrieval, call3);
            db.CrystalBallScenarios.Add(scenario);
        }

        if (retrieval is not null)
        {
            foreach (var historicalEvent in retrieval.HistoricalEvents)
            {
                db.CrystalBallHistoricalEventReferences.Add(new CrystalBallHistoricalEventReference
                {
                    ReferenceId = Guid.NewGuid(),
                    AnalysisId = analysisId,
                    HistoricalEventId = historicalEvent.HistoricalEventId,
                    ReferenceKey = Limit(historicalEvent.ReferenceKey, 80),
                    EventName = historicalEvent.EventName,
                    EventType = historicalEvent.EventType,
                    Description = historicalEvent.Description,
                    IsVerified = historicalEvent.IsVerified
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static CrystalBallAiAttempt CopyAttemptForPersistence(CrystalBallAiAttempt attempt, Guid analysisId) => new()
    {
        AttemptId = attempt.AttemptId,
        AnalysisId = analysisId,
        AiPurpose = attempt.AiPurpose,
        Provider = attempt.Provider,
        Model = attempt.Model,
        AttemptNumber = attempt.AttemptNumber,
        Status = attempt.Status,
        ErrorCode = attempt.ErrorCode,
        ErrorMessage = attempt.ErrorMessage,
        LatencyMs = attempt.LatencyMs,
        InputTokens = attempt.InputTokens,
        OutputTokens = attempt.OutputTokens,
        EstimatedCost = attempt.EstimatedCost,
        PromptVersion = attempt.PromptVersion,
        SchemaVersion = attempt.SchemaVersion,
        Retryable = attempt.Retryable,
        FallbackUsed = attempt.FallbackUsed,
        OccurredAt = attempt.OccurredAt
    };

    private static CrystalBallScenario CreateScenario(
        ApplicationDbContext db,
        CrystalBallAnalysis analysis,
        Call2Output call2,
        CrystalBallRetrievalResult retrieval,
        PortfolioPlaybookResult? call3)
    {
        var output = call2.Scenario;
        var scenarioId = Guid.NewGuid();
        var scenario = new CrystalBallScenario
        {
            ScenarioId = scenarioId,
            AnalysisId = analysis.AnalysisId,
            ScenarioTitle = output.Title,
            ScenarioFamily = output.ScenarioFamily,
            ScenarioVariant = output.ScenarioLabel,
            ScenarioLabel = output.ScenarioLabel,
            ScenarioType = output.ScenarioType,
            ScenarioTypeConfidence = output.ScenarioTypeConfidence,
            ScenarioTypeSource = output.ScenarioTypeSource,
            SectorTaxonomyVersion = retrieval.SectorTaxonomyVersion,
            BaseCase = output.BaseCase,
            UpsideCase = output.UpsideCase,
            DownsideCase = output.DownsideCase,
            UnverifiedClaimPathsJson = JsonSerializer.Serialize(call2.UnverifiedClaimPaths, JsonOptions),
            MonitoringPlanJson = JsonSerializer.Serialize(call3?.Output?.MonitoringPlan ?? [], JsonOptions),
            Disclaimer = call3?.Output?.Disclaimer,
            TimeHorizon = output.TimeHorizon,
            OverallMarketImpact = output.OverallMarketImpact,
            AnalysisConfidence = output.AnalysisConfidence,
            CreatedAt = analysis.CreatedAt
        };

        var nodeIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var node in call2.TransmissionGraph.Nodes)
        {
            if (!nodeIds.TryAdd(node.NodeId, Guid.NewGuid()))
            {
                throw new InvalidOperationException($"Call 2 contained duplicate graph node id '{node.NodeId}'.");
            }

            scenario.Nodes.Add(new CrystalBallScenarioNode
            {
                NodeId = nodeIds[node.NodeId],
                ScenarioId = scenarioId,
                NodeType = node.NodeType,
                Label = node.Label,
                OmmSectorId = node.OmmSectorId,
                OmmSubsectorId = node.OmmSubsectorId
            });
        }

        foreach (var edge in call2.TransmissionGraph.Edges)
        {
            scenario.Edges.Add(new CrystalBallScenarioEdge
            {
                EdgeId = Guid.NewGuid(),
                ScenarioId = scenarioId,
                FromNodeId = nodeIds[edge.FromNodeId],
                ToNodeId = nodeIds[edge.ToNodeId],
                Relationship = edge.Relationship,
                ImpactDirection = edge.ImpactDirection,
                ImpactStrength = edge.ImpactStrength,
                Rationale = edge.Rationale
            });
        }

        foreach (var impact in call2.SectorImpacts)
        {
            scenario.SectorImpacts.Add(new CrystalBallSectorImpact
            {
                ImpactId = Guid.NewGuid(),
                ScenarioId = scenarioId,
                OmmSectorId = impact.OmmSectorId,
                OmmSubsectorId = impact.OmmSubsectorId,
                SubsectorCode = impact.OmmSubsectorCode,
                ImpactDirection = impact.ImpactDirection,
                ImpactStrength = impact.ImpactStrength,
                OpportunityOrRisk = impact.OpportunityOrRisk,
                TimeHorizon = impact.TimeHorizon,
                Rationale = impact.Rationale,
                Confidence = output.AnalysisConfidence,
                MonitoringTriggersJson = JsonSerializer.Serialize(impact.MonitoringTriggers, JsonOptions)
            });
        }

        if (call3?.Output is { } call3Output && retrieval.PortfolioSnapshot is { } snapshot)
        {
            var exposuresByToken = call3.CalculatedExposures.ToDictionary(e => e.Holding.HoldingToken, StringComparer.Ordinal);
            var holdingsByToken = snapshot.Holdings.ToDictionary(h => h.HoldingToken, StringComparer.Ordinal);

            foreach (var impact in call3Output.PortfolioImpacts)
            {
                if (!holdingsByToken.TryGetValue(impact.HoldingToken, out var holding))
                {
                    throw new InvalidOperationException("Validated Call 3 output referenced a holding outside the authorised snapshot.");
                }

                exposuresByToken.TryGetValue(impact.HoldingToken, out var exposure);
                scenario.PortfolioImpacts.Add(new CrystalBallPortfolioImpact
                {
                    ImpactId = Guid.NewGuid(),
                    ScenarioId = scenarioId,
                    HoldingId = holding.RealPositionId,
                    AssetIdentifierType = holding.AssetIdentifierType.ToString(),
                    AssetIdentifier = holding.TickerOrCode,
                    HoldingName = null,
                    AssetType = holding.AssetType,
                    OmmSectorId = holding.OmmSectorId,
                    OmmSubsectorId = holding.OmmSubsectorId,
                    SubsectorCode = holding.SubsectorCode,
                    PortfolioWeight = exposure?.PortfolioWeightPct,
                    ScenarioSensitivity = impact.ScenarioSensitivity,
                    ExposurePriorityScore = exposure?.ExposurePriorityScore,
                    ImpactDirection = impact.ImpactDirection,
                    OpportunityOrRisk = impact.OpportunityOrRisk,
                    Rationale = impact.Rationale,
                    MonitoringTriggersJson = JsonSerializer.Serialize(impact.MonitoringTriggers, JsonOptions),
                    DataCompleteness = holding.DataCompleteness
                });
            }

            var professionalView = call3Output.ProfessionalView;
            scenario.Recommendations.Add(new CrystalBallRecommendation
            {
                RecommendationId = Guid.NewGuid(),
                ScenarioId = scenarioId,
                RecommendationAction = professionalView.PrimaryRecommendation,
                Confidence = professionalView.Confidence,
                Rationale = professionalView.Rationale,
                SuggestedAction = professionalView.SuggestedAction,
                ConditionsJson = JsonSerializer.Serialize(new
                {
                    conditions = professionalView.Conditions,
                    summary = professionalView.ConditionSummary
                }, JsonOptions),
                SuitabilityStatus = professionalView.RecommendationStatus,
                CreatedAt = analysis.CreatedAt
            });
        }

        var retrievedUrls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in call2.Sources)
        {
            if (string.IsNullOrWhiteSpace(source.Url))
            {
                continue;
            }

            var url = source.Url.Trim();
            if (!retrievedUrls.Contains(url))
            {
                throw new InvalidOperationException("Call 2 returned a source URL that was not retrieved by OMM.");
            }

            db.CrystalBallSources.Add(new CrystalBallSource
            {
                SourceId = Guid.NewGuid(),
                AnalysisId = analysis.AnalysisId,
                SourceType = "EXTERNAL",
                Title = source.Title,
                Publisher = source.Publisher,
                Url = url,
                RetrievedAt = analysis.CreatedAt,
                UsedFor = "Scenario analysis"
            });
        }

        return scenario;
    }

    private CrystalBallAiAttempt CreateAttempt(AiPurpose purpose, AiCompletionResult result)
    {
        var (promptVersion, schemaVersion) = purpose switch
        {
            AiPurpose.QuestionUnderstanding => (Call1QuestionUnderstandingPrompt.PromptVersion, Call1QuestionUnderstandingPrompt.SchemaVersion),
            AiPurpose.ScenarioAnalysis => (Call2ScenarioMapPrompt.PromptVersion, Call2ScenarioMapPrompt.SchemaVersion),
            AiPurpose.PortfolioPlaybook => (Call3PortfolioPlaybookPrompt.PromptVersion, Call3PortfolioPlaybookPrompt.SchemaVersion),
            _ => ("v1", "v1")
        };

        return new CrystalBallAiAttempt
        {
            AttemptId = Guid.NewGuid(),
            AiPurpose = purpose.ToString(),
            Provider = aiProvider.ProviderName,
            Model = result.ModelUsed ?? "unknown",
            AttemptNumber = Math.Max(1, result.Attempts),
            Status = result.IsCacheHit ? "CACHED" : result.Succeeded ? "SUCCEEDED" : "FAILED",
            ErrorCode = result.ErrorCode is null ? null : Limit(result.ErrorCode, 60),
            ErrorMessage = result.ErrorMessage,
            LatencyMs = (int)Math.Clamp(result.LatencyMs, 0, int.MaxValue),
            InputTokens = Math.Max(0, result.InputTokens),
            OutputTokens = Math.Max(0, result.OutputTokens),
            EstimatedCost = Math.Round(Math.Max(0m, result.EstimatedCostUsd), 6, MidpointRounding.AwayFromZero),
            PromptVersion = Limit(promptVersion, 30),
            SchemaVersion = Limit(schemaVersion, 30),
            Retryable = result.IsRetryable,
            FallbackUsed = false,
            OccurredAt = timeProvider.GetUtcNow()
        };
    }

    private async Task<OrchestratorResult> GetResultForExistingAsync(
        CrystalBallAnalysis existing,
        string memberId,
        CancellationToken ct)
    {
        var analysis = await jobService.GetByIdAsync(existing.AnalysisId, memberId, ct) ?? existing;
        return new OrchestratorResult(
            analysis.Status is CrystalBallJobStatus.COMPLETED or CrystalBallJobStatus.PARTIALLY_COMPLETED,
            analysis,
            analysis.Status switch
            {
                CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION => "This analysis is awaiting your clarification.",
                CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED => "This saved request was previously stopped by a configured usage limit. Submit a new analysis to check your current allowance and see its specific limit details.",
                CrystalBallJobStatus.FAILED_RATE_LIMITED => "Another Crystal Ball analysis is already running for your account. Please try again later.",
                CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE => DatabaseUnavailableMessage,
                CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE => ProviderUnavailableMessage,
                CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID => InvalidOutputMessage,
                CrystalBallJobStatus.PARTIALLY_COMPLETED => PartialResultMessage,
                _ => null
            },
            [],
            IsIdempotentReplay: true);
    }

    private static void MergeStageStates(
        CrystalBallAnalysis analysis,
        IReadOnlyDictionary<string, CrystalBallStageState>? stageStates)
    {
        if (stageStates is null || stageStates.Count == 0)
        {
            return;
        }

        var current = JsonSerializer.Deserialize<Dictionary<string, string>>(analysis.StageStatesJson, JsonOptions)
                      ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in stageStates)
        {
            current[key] = value.ToString();
        }

        analysis.StageStatesJson = JsonSerializer.Serialize(current, JsonOptions);
    }

    private static string CreateClarificationKey(Guid parentAnalysisId, string text)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        return $"clarification:{parentAnalysisId:N}:{hash}"[..80];
    }

    private static string NormalizeQuestion(string question) =>
        string.Join(' ', question.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static Call1Output CreatePreflightQuestion() => new(
        PrimaryIntent: "UNKNOWN",
        SecondaryIntents: [],
        ClaimStatus: "NOT_CHECKED",
        FinancialRelevance: "UNKNOWN",
        Confidence: 0m,
        TimeFraming: new Call1TimeFraming("CURRENT", null, "UNSPECIFIED", "UNKNOWN", []),
        PortfolioAnalysisApplicable: false,
        Entities: new Call1Entities([], [], [], [], [], [], [], []),
        RequiredData: [],
        ClarifyingQuestions: []);

    private static string Limit(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    private static bool IsTerminal(CrystalBallJobStatus status) => status is
        CrystalBallJobStatus.COMPLETED or
        CrystalBallJobStatus.PARTIALLY_COMPLETED or
        CrystalBallJobStatus.FAILED_VALIDATION or
        CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE or
        CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID or
        CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE or
        CrystalBallJobStatus.FAILED_EXTERNAL_DATA_UNAVAILABLE or
        CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED or
        CrystalBallJobStatus.FAILED_RATE_LIMITED or
        CrystalBallJobStatus.CANCELLED_BY_USER;

    private static bool IsDatabaseException(Exception exception) =>
        exception is DbUpdateException or DbException or TimeoutException ||
        exception.InnerException is not null && IsDatabaseException(exception.InnerException);

    private void LogValidationFailure(
        Guid analysisId,
        string stage,
        IReadOnlyList<string> freshErrors,
        IReadOnlyList<string> serviceErrors)
    {
        var errors = freshErrors.Count > 0 ? freshErrors : serviceErrors;
        logger.LogWarning("Crystal Ball {Stage} validation failed for analysis {AnalysisId}: {ValidationErrors}",
            stage, analysisId, string.Join("; ", errors));
    }

    private static bool IsAiOutputFailure(AiCompletionResult result) =>
        result.Succeeded || result.IsSafetyRefusal || result.ErrorCode is "INVALID_JSON" or "EMPTY_RESPONSE" or "OUTPUT_TOKEN_LIMIT";

    private static OrchestratorResult Rejected(string message) => new(false, null, message, []);

    private static OrchestratorResult FeatureDisabled() =>
        new(false, null, FeatureDisabledMessage, [], IsFeatureDisabled: true);

    private static OrchestratorResult FailedWithoutAnalysis(CrystalBallJobStatus status, string message) =>
        new(false, new CrystalBallAnalysis { Status = status }, message, []);
}