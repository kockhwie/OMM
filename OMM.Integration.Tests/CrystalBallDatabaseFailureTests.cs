using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Public.Data;
using OMM.Public.Services.CrystalBall;
using OMM.Shared.CrystalBall;
using OMM.Shared.Subscription;

namespace OMM.Integration.Tests;

public sealed class CrystalBallDatabaseFailureTests
{
    [Fact]
    public async Task RunAnalysisAsync_UnavailableEntitlementFailsBeforeQuestionAnalysis()
    {
        var entitlement = new UnavailableEntitlementService();
        var questionAnalysis = new CountingQuestionUnderstandingService();
        var service = new CrystalBallOrchestrationService(
            new AuthenticatedStateProvider("member-1"),
            new HttpContextAccessor(),
            entitlement,
            jobService: null!,
            retrievalService: null!,
            questionUnderstandingService: questionAnalysis,
            scenarioAnalysisService: null!,
            portfolioPlaybookService: null!,
            aiProvider: null!,
            dbContextFactory: null!,
            Options.Create(new CrystalBallQuotaOptions()),
            Options.Create(new CrystalBallAiOptions()),
            new OptionsMonitor<CrystalBallFeatureOptions>(
                new OptionsFactory<CrystalBallFeatureOptions>([], []),
                [],
                new OptionsCache<CrystalBallFeatureOptions>()),
            TimeProvider.System,
            NullLogger<CrystalBallOrchestrationService>.Instance);

        var result = await service.RunAnalysisAsync(new OrchestratorRequest(
            "What if inflation rises?",
            "database-failure-test",
            MemberAiProcessingConsent: true), ct: TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE, result.Status);
        Assert.Equal(1, entitlement.GetEntitlementCalls);
        Assert.Equal(0, entitlement.EvaluateRuntimeModeCalls);
        Assert.Equal(0, questionAnalysis.CallCount);
    }

    private sealed class AuthenticatedStateProvider(string memberId) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, memberId)],
                authenticationType: "Test");
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity)));
        }
    }

    private sealed class UnavailableEntitlementService : ISubscriptionEntitlementService
    {
        public int GetEntitlementCalls { get; private set; }
        public int EvaluateRuntimeModeCalls { get; private set; }

        public Task<MemberEntitlement> GetEntitlementAsync(string? userId, CancellationToken cancellationToken = default)
        {
            GetEntitlementCalls++;
            return Task.FromResult(MemberEntitlement.CreateUnavailable(userId));
        }

        public Task<RuntimeModeEvaluation> EvaluateRuntimeModeAsync(string? userId, string requestedMode, CancellationToken cancellationToken = default)
        {
            EvaluateRuntimeModeCalls++;
            throw new InvalidOperationException("Runtime mode must not be evaluated when entitlement data is unavailable.");
        }

        public void InvalidateEntitlementCache(string userId) => throw new NotSupportedException();
    }

    private sealed class CountingQuestionUnderstandingService : IQuestionUnderstandingService
    {
        public int CallCount { get; private set; }

        public Task<QuestionUnderstandingResult> UnderstandAsync(
            string userQuestion,
            string correlationId,
            string? optionalMarketContext = null,
            bool capturePromptTrace = false,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            throw new InvalidOperationException("AI question analysis must not run when entitlement data is unavailable.");
        }
    }
}
