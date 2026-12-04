using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Shared.CrystalBall;
using Xunit;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class Call3PortfolioPlaybookTests
{
    private sealed class CountingAiProvider(string response) : IAiProvider
    {
        public string ProviderName => "Fake";
        public int CallCount { get; private set; }

        public Task<AiCompletionResult> CompleteJsonAsync(AiCompletionRequest request, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new AiCompletionResult(true, response, "test-model", 1, 100, 50, 250, 0m, false, false));
        }
    }

    private static readonly CrystalBallPortfolioSnapshot Snapshot = new(
        SnapshotId: Guid.NewGuid(),
        CapturedAt: DateTimeOffset.UtcNow,
        TotalInvestableValue: 100_000m,
        AssetBand: "RM100K_TO_RM250K",
        DenominatorBasis: "TOTAL_POSITIVE_MINES",
        Holdings:
        [
            new MinimisedHoldingContext(
                HoldingToken: "h_abc123",
                AssetIdentifierType: AssetIdentifierType.BURSA_TICKER,
                AssetType: "Stocks",
                DisplayLabel: "Inari Amertron",
                TickerOrCode: "0166",
                MarketCode: "MAIN",
                Currency: "MYR",
                WeightBand: "15_TO_30_PCT",
                OmmSectorId: 4,
                OmmSubsectorId: 17,
                SubsectorCode: "SEMICONDUCTORS",
                DataCompleteness: "COMPLETE",
                RealMineId: Guid.NewGuid(),
                RealPositionId: Guid.NewGuid(),
                ExactValue: 25_000m,
                ExactWeightPct: 25.0000m)
        ]);

    private const string ValidCall3Json = """
        {
          "portfolio_impacts": [
            {
              "holding_token": "h_abc123",
              "impact_direction": "NEGATIVE",
              "scenario_sensitivity": "HIGH",
              "opportunity_or_risk": "RISK",
              "rationale": "High semiconductor supply-chain exposure.",
              "monitoring_triggers": ["Semiconductor order backlog"]
            }
          ],
          "professional_view": {
            "recommendation_status": "APPLICABLE",
            "primary_recommendation": "REDUCE_CONCENTRATION",
            "confidence": "MEDIUM",
            "rationale": "Tech concentration is meaningful.",
            "suggested_action": "Consider gradual diversification.",
            "conditions": [
              { "condition_type": "SECTOR_EXPOSURE_ABOVE_THRESHOLD", "sector": "TECH", "threshold": 20.0, "current_value": "25.0", "met": true }
            ],
            "condition_summary": ["AI-linked exposure is above 20%"]
          },
          "monitoring_plan": ["Monitor hyperscaler capex guidance."],
          "disclaimer": "Educational scenario analysis only, not personalised financial advice."
        }
        """;

    private static MinimisedHoldingContext CreateHolding(
        string token,
        decimal weightPct,
        int? sectorId = 4,
        string dataCompleteness = "COMPLETE",
        string weightBand = "15_TO_30_PCT") => new(
            HoldingToken: token,
            AssetIdentifierType: AssetIdentifierType.BURSA_TICKER,
            AssetType: "Stocks",
            DisplayLabel: token,
            TickerOrCode: null,
            MarketCode: "MAIN",
            Currency: "MYR",
            WeightBand: weightBand,
            OmmSectorId: sectorId,
            OmmSubsectorId: sectorId.HasValue ? 17 : null,
            SubsectorCode: sectorId.HasValue ? "SEMICONDUCTORS" : null,
            DataCompleteness: dataCompleteness,
            RealMineId: Guid.NewGuid(),
            RealPositionId: Guid.NewGuid(),
            ExactValue: weightPct * 1_000m,
            ExactWeightPct: weightPct);

    private static CrystalBallPortfolioSnapshot CreateSnapshot(params MinimisedHoldingContext[] holdings) => new(
        SnapshotId: Guid.NewGuid(),
        CapturedAt: DateTimeOffset.UtcNow,
        TotalInvestableValue: holdings.Length == 0 ? 0m : 100_000m,
        AssetBand: holdings.Length == 0 ? "UNKNOWN" : "RM50K_TO_RM100K",
        DenominatorBasis: "TOTAL_POSITIVE_MINES",
        Holdings: holdings);

    private static string BuildCall3Json(
        IReadOnlyList<Call3PortfolioImpact> impacts,
        string recommendationStatus = "APPLICABLE",
        string recommendation = "MONITOR_EXPOSURE") => JsonSerializer.Serialize(new Call3Output(
            PortfolioImpacts: impacts,
            ProfessionalView: new Call3ProfessionalView(
                RecommendationStatus: recommendationStatus,
                PrimaryRecommendation: recommendation,
                Confidence: "MEDIUM",
                Rationale: "The recommendation reflects the supplied portfolio context.",
                SuggestedAction: "Review the stated conditions.",
                Conditions: [],
                ConditionSummary: []),
            MonitoringPlan: ["Review relevant market developments."],
            Disclaimer: "Educational scenario analysis only."));

    private static Call3PortfolioImpact CreateImpact(
        string token,
        string direction = "NEGATIVE",
        string sensitivity = "HIGH",
        string opportunityOrRisk = "RISK") => new(
            HoldingToken: token,
            ImpactDirection: direction,
            ScenarioSensitivity: sensitivity,
            OpportunityOrRisk: opportunityOrRisk,
            Rationale: "Assessment is limited to the supplied holding context.",
            MonitoringTriggers: ["Review relevant market developments."]);

    [Fact]
    public void ValidateAndParse_ValidPayload_ComputesDeterministicExposureScore()
    {
        var (output, errors) = Call3OutputValidator.ValidateAndParse(ValidCall3Json, Snapshot);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Equal("REDUCE_CONCENTRATION", output.ProfessionalView.PrimaryRecommendation);

        var calculated = ExposurePriorityEngine.Calculate(output.PortfolioImpacts, Snapshot);
        var exposure = Assert.Single(calculated);
        Assert.Equal(25.0000m, exposure.PortfolioWeightPct);
        Assert.Equal(0.8m, exposure.SensitivityMultiplier);
        Assert.Equal(20.0000m, exposure.ExposurePriorityScore);
    }

    [Fact]
    public void EmptyPortfolio_HasNoCalculatedExposureAndRequiresInsufficientDataRecommendation()
    {
        var snapshot = CreateSnapshot();
        var json = BuildCall3Json([], "INSUFFICIENT_DATA", "NO_ACTION_REQUIRED");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(json, snapshot);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Empty(output.PortfolioImpacts);
        Assert.Equal("INSUFFICIENT_DATA", output.ProfessionalView.RecommendationStatus);
        Assert.Equal("NO_ACTION_REQUIRED", output.ProfessionalView.PrimaryRecommendation);
        Assert.Empty(ExposurePriorityEngine.Calculate(output.PortfolioImpacts, snapshot));
    }

    [Fact]
    public void MultiAssetPortfolio_CalculatesAndOrdersEachExposureDeterministically()
    {
        var snapshot = CreateSnapshot(
            CreateHolding("h_largest", 50m, weightBand: "OVER_30_PCT"),
            CreateHolding("h_mid", 30m),
            CreateHolding("h_small", 20m, weightBand: "15_TO_30_PCT"));
        var json = BuildCall3Json(
        [
            CreateImpact("h_mid", "POSITIVE", "LOW", "OPPORTUNITY"),
            CreateImpact("h_small", "MIXED", "MEDIUM", "MIXED"),
            CreateImpact("h_largest")
        ], recommendation: "DIVERSIFY");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(json, snapshot);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Equal("DIVERSIFY", output.ProfessionalView.PrimaryRecommendation);
        var calculated = ExposurePriorityEngine.Calculate(output.PortfolioImpacts, snapshot);
        Assert.Collection(
            calculated,
            exposure =>
            {
                Assert.Equal("h_largest", exposure.Holding.HoldingToken);
                Assert.Equal(50m, exposure.PortfolioWeightPct);
                Assert.Equal(40m, exposure.ExposurePriorityScore);
            },
            exposure =>
            {
                Assert.Equal("h_small", exposure.Holding.HoldingToken);
                Assert.Equal(20m, exposure.PortfolioWeightPct);
                Assert.Equal(10m, exposure.ExposurePriorityScore);
            },
            exposure =>
            {
                Assert.Equal("h_mid", exposure.Holding.HoldingToken);
                Assert.Equal(30m, exposure.PortfolioWeightPct);
                Assert.Equal(9m, exposure.ExposurePriorityScore);
            });
    }

    [Fact]
    public void ConcentratedPortfolio_UsesBackendWeightAndAcceptsConcentrationRecommendation()
    {
        var snapshot = CreateSnapshot(CreateHolding("h_concentrated", 85m, weightBand: "OVER_30_PCT"));
        var json = BuildCall3Json(
            [CreateImpact("h_concentrated")],
            recommendation: "REDUCE_CONCENTRATION");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(json, snapshot);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Equal("REDUCE_CONCENTRATION", output.ProfessionalView.PrimaryRecommendation);
        var exposure = Assert.Single(ExposurePriorityEngine.Calculate(output.PortfolioImpacts, snapshot));
        Assert.Equal(85m, exposure.PortfolioWeightPct);
        Assert.Equal(68m, exposure.ExposurePriorityScore);
        Assert.Equal("VERY_HIGH", ExposurePriorityEngine.GetDisplayBand(exposure.ExposurePriorityScore));
    }

    [Fact]
    public void HighDebtPortfolio_ProvidesOnlyCategoricalResilienceContextAndAcceptsDebtReviewRecommendation()
    {
        var snapshot = CreateSnapshot(CreateHolding("h_debt", 20m)) with
        {
            FinancialResilience = new MinimisedFinancialResilienceContext(
                "RECORDED",
                "RECURRING_INCOME_RECORDED",
                "UNDER_1_MONTH",
                "OVER_60_PCT")
        };
        var scenario = new Call2Output(
            new Call2Scenario("Scenario", "FAMILY", "Label", "UNKNOWN", null, "NONE", "Base", null, null, "SHORT_TERM", "MIXED", "MEDIUM"),
            new Call2TransmissionGraph([], []),
            [],
            null,
            []);
        var content = Call3PortfolioPlaybookPrompt.BuildUserContent(scenario, snapshot);
        var json = BuildCall3Json(
            [CreateImpact("h_debt")],
            recommendation: "REVIEW_CASH_AND_DEBT");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(json, snapshot);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Equal("REVIEW_CASH_AND_DEBT", output.ProfessionalView.PrimaryRecommendation);
        Assert.Contains("UNDER_1_MONTH", content);
        Assert.Contains("OVER_60_PCT", content);
        Assert.DoesNotContain("20000", content);
        Assert.DoesNotContain(snapshot.Holdings[0].RealMineId.ToString(), content);
        Assert.DoesNotContain(snapshot.Holdings[0].RealPositionId!.Value.ToString(), content);
    }

    [Fact]
    public void IncompletePortfolio_PreservesKnownWeightAndAcceptsInsufficientImpactClassification()
    {
        var snapshot = CreateSnapshot(CreateHolding(
            "h_unmapped",
            20m,
            sectorId: null,
            dataCompleteness: "PARTIAL_UNMAPPED_SECTOR"));
        var json = BuildCall3Json(
        [
            CreateImpact(
                "h_unmapped",
                "INSUFFICIENT_INFORMATION",
                "VERY_LOW",
                "INSUFFICIENT_INFORMATION")
        ],
        "INSUFFICIENT_DATA",
        "REVIEW_POSITION");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(json, snapshot);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Equal("INSUFFICIENT_DATA", output.ProfessionalView.RecommendationStatus);
        Assert.Equal("REVIEW_POSITION", output.ProfessionalView.PrimaryRecommendation);
        var exposure = Assert.Single(ExposurePriorityEngine.Calculate(output.PortfolioImpacts, snapshot));
        Assert.Equal(20m, exposure.PortfolioWeightPct);
        Assert.Equal(2m, exposure.ExposurePriorityScore);
        Assert.Equal("PARTIAL_UNMAPPED_SECTOR", exposure.Holding.DataCompleteness);
    }

    [Fact]
    public void ValidateAndParse_UnknownHoldingToken_FailsValidation()
    {
        var badJson = ValidCall3Json.Replace("\"h_abc123\"", "\"h_unknown999\"");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(badJson, Snapshot);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("not in the authorised snapshot"));
    }

    [Fact]
    public void ValidateAndParse_ForbiddenPortfolioWeightField_FailsValidation()
    {
        var badJson = ValidCall3Json.Replace("\"rationale\": \"High semiconductor", "\"portfolio_weight\": 25.0, \"rationale\": \"High semiconductor");

        var (output, errors) = Call3OutputValidator.ValidateAndParse(badJson, Snapshot);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("portfolio_weight"));
    }

    [Fact]
    public void ExposurePriorityDisplayBand_UsesPlanThresholds()
    {
        Assert.Equal("UNKNOWN", ExposurePriorityEngine.GetDisplayBand(null));
        Assert.Equal("UNKNOWN", ExposurePriorityEngine.GetDisplayBand(-0.1m));
        Assert.Equal("NO_EXPOSURE", ExposurePriorityEngine.GetDisplayBand(0m));
        Assert.Equal("LOW", ExposurePriorityEngine.GetDisplayBand(1.04m));
        Assert.Equal("MODERATE", ExposurePriorityEngine.GetDisplayBand(1.05m));
        Assert.Equal("MODERATE", ExposurePriorityEngine.GetDisplayBand(3.04m));
        Assert.Equal("SIGNIFICANT", ExposurePriorityEngine.GetDisplayBand(3.05m));
        Assert.Equal("SIGNIFICANT", ExposurePriorityEngine.GetDisplayBand(6.04m));
        Assert.Equal("HIGH", ExposurePriorityEngine.GetDisplayBand(6.05m));
        Assert.Equal("HIGH", ExposurePriorityEngine.GetDisplayBand(10.04m));
        Assert.Equal("VERY_HIGH", ExposurePriorityEngine.GetDisplayBand(10.05m));
    }

    [Fact]
    public void BuildUserContent_IncludesOnlyCategoricalFinancialResilienceData()
    {
        var scenario = new Call2Output(
            new Call2Scenario("Scenario", "FAMILY", "Label", "UNKNOWN", null, "NONE", "Base", null, null, "SHORT_TERM", "MIXED", "MEDIUM"),
            new Call2TransmissionGraph([], []),
            [],
            null,
            []);
        var snapshot = Snapshot with
        {
            FinancialResilience = new MinimisedFinancialResilienceContext(
                "RECORDED",
                "RECURRING_INCOME_RECORDED",
                "1_TO_3_MONTHS",
                "20_TO_40_PCT")
        };

        var userContent = Call3PortfolioPlaybookPrompt.BuildUserContent(scenario, snapshot);

        Assert.Contains("RECORDED", userContent);
        Assert.Contains("RECURRING_INCOME_RECORDED", userContent);
        Assert.Contains("1_TO_3_MONTHS", userContent);
        Assert.Contains("20_TO_40_PCT", userContent);
        Assert.DoesNotContain(Snapshot.Holdings[0].RealMineId.ToString(), userContent);
        Assert.DoesNotContain(Snapshot.Holdings[0].RealPositionId!.Value.ToString(), userContent);
        Assert.DoesNotContain(Snapshot.TotalInvestableValue.ToString(CultureInfo.InvariantCulture), userContent);
        Assert.DoesNotContain(Snapshot.Holdings[0].ExactValue.ToString(CultureInfo.InvariantCulture), userContent);
    }

    [Fact]
    public void BuildUserContent_IncludesCategoricalPropertyDataWithoutSensitiveValues()
    {
        var propertyMineId = Guid.NewGuid();
        var propertyPositionId = Guid.NewGuid();
        var propertyHolding = new MinimisedHoldingContext(
            HoldingToken: "h_property1",
            AssetIdentifierType: AssetIdentifierType.PROPERTY_ID,
            AssetType: "PropertyResidential",
            DisplayLabel: "Unit 12-03, confidential property address",
            TickerOrCode: null,
            MarketCode: null,
            Currency: "MYR",
            WeightBand: "OVER_30_PCT",
            OmmSectorId: null,
            OmmSubsectorId: null,
            SubsectorCode: null,
            DataCompleteness: "PARTIAL_PROPERTY_CONTEXT",
            RealMineId: propertyMineId,
            RealPositionId: propertyPositionId,
            ExactValue: 425_000m,
            ExactWeightPct: 42.5m)
        {
            PropertyExposure = new MinimisedPropertyExposureContext(
                PropertyType: "CONDOMINIUM",
                ValuationBand: "RM300K_TO_RM600K",
                OwnershipBand: "OVER_50_TO_75_PCT",
                RentalIncomeBand: "RM1K_TO_RM3K",
                MortgageStatus: "MORTGAGE_RECORDED",
                MortgageBalanceBand: "RM100K_TO_RM300K",
                MortgagePaymentBand: "RM1K_TO_RM3K")
        };
        var snapshot = Snapshot with { Holdings = [propertyHolding] };
        var scenario = new Call2Output(
            new Call2Scenario("Scenario", "FAMILY", "Label", "UNKNOWN", null, "NONE", "Base", null, null, "SHORT_TERM", "MIXED", "MEDIUM"),
            new Call2TransmissionGraph([], []),
            [],
            null,
            []);

        var userContent = Call3PortfolioPlaybookPrompt.BuildUserContent(scenario, snapshot);

        Assert.Contains("h_property1", userContent);
        Assert.Contains("CONDOMINIUM", userContent);
        Assert.Contains("RM300K_TO_RM600K", userContent);
        Assert.Contains("OVER_50_TO_75_PCT", userContent);
        Assert.Contains("RM1K_TO_RM3K", userContent);
        Assert.Contains("MORTGAGE_RECORDED", userContent);
        Assert.DoesNotContain("Unit 12-03", userContent);
        Assert.DoesNotContain("confidential property address", userContent);
        Assert.DoesNotContain(propertyMineId.ToString(), userContent);
        Assert.DoesNotContain(propertyPositionId.ToString(), userContent);
        Assert.DoesNotContain("425000", userContent);
        Assert.DoesNotContain("42.5", userContent);
    }

    [Fact]
    public async Task AnalysePortfolioAsync_CachesWithinMemberButNotAcrossMembers()
    {
        var provider = new CountingAiProvider(ValidCall3Json);
        var cache = new InMemoryCrystalBallCache();
        var service = new PortfolioPlaybookService(
            provider,
            new AiModelCircuitBreaker(
                Options.Create(new CrystalBallAiOptions()),
                TimeProvider.System,
                NullLogger<AiModelCircuitBreaker>.Instance),
            NullLogger<PortfolioPlaybookService>.Instance,
            cache);
        var scenario = new Call2Output(
            new Call2Scenario("Scenario", "FAMILY", "Label", "UNKNOWN", null, "NONE", "Base", null, null, "SHORT_TERM", "MIXED", "MEDIUM"),
            new Call2TransmissionGraph([], []),
            [],
            null,
            []);

        var first = await service.AnalysePortfolioAsync(
            scenario,
            Snapshot,
            "first-correlation",
            memberId: "member-1",
            cancellationToken: TestContext.Current.CancellationToken);
        var sameMember = await service.AnalysePortfolioAsync(
            scenario,
            Snapshot,
            "second-correlation",
            memberId: "member-1",
            cancellationToken: TestContext.Current.CancellationToken);
        var differentMember = await service.AnalysePortfolioAsync(
            scenario,
            Snapshot,
            "third-correlation",
            memberId: "member-2",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(first.Succeeded);
        Assert.True(sameMember.AiResult.IsCacheHit);
        Assert.False(differentMember.AiResult.IsCacheHit);
        Assert.Equal(2, provider.CallCount);
        Assert.Equal(20m, sameMember.CalculatedExposures[0].ExposurePriorityScore);
    }
}
