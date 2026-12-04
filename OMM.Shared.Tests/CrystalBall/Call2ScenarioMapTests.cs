using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Shared.CrystalBall;
using Xunit;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class Call2ScenarioMapTests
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

    private static readonly Call1Output WhatIfCall1 = new(
        PrimaryIntent: "WHAT_IF",
        SecondaryIntents: ["SECTOR_SCENARIO"],
        ClaimStatus: "NOT_APPLICABLE",
        FinancialRelevance: "HIGH",
        Confidence: 0.9m,
        TimeFraming: new("FUTURE", 2027, "MEDIUM_TERM", "HYPOTHETICAL", []),
        PortfolioAnalysisApplicable: true,
        Entities: new([], [], ["Technology"], ["Malaysia"], [], [], [], ["AI capex slowdown"]),
        RequiredData: ["SECTOR_TAXONOMY"],
        ClarifyingQuestions: []);

    private static readonly Call1Output RumourCall1 = WhatIfCall1 with
    {
        PrimaryIntent = "RUMOUR",
        ClaimStatus = "UNVERIFIED",
        TimeFraming = new("PRESENT", null, "SHORT_TERM", "RUMOUR", [])
    };

    private static readonly IReadOnlyList<SectorTaxonomyItem> ValidSectors =
    [
        new(4, "TECH", "Technology", "MY", [new(17, "SEMICONDUCTORS", "Semiconductors")])
    ];

    private const string ValidCall2Json = """
        {
          "scenario": {
            "title": "AI investment cycle cools sharply",
            "scenario_family": "TECHNOLOGY_VALUATION_RESET",
            "scenario_label": "AI investment cycle cools sharply",
            "scenario_type": "TECHNOLOGY_VALUATION_RESET",
            "scenario_type_confidence": 0.82,
            "scenario_type_source": "AI_PROPOSED",
            "base_case": "AI capital spending slows, pressuring valuations.",
            "upside_case": "AI demand remains resilient.",
            "downside_case": "Sharp capex cuts trigger earnings downgrades.",
            "time_horizon": "MEDIUM_TERM",
            "overall_market_impact": "MIXED",
            "analysis_confidence": "MEDIUM"
          },
          "transmission_graph": {
            "nodes": [
              { "node_id": "n1", "node_type": "EVENT", "label": "AI capex slowdown" },
              { "node_id": "n2", "node_type": "SUBSECTOR", "omm_sector_id": 4, "omm_subsector_id": 17, "omm_subsector_code": "SEMICONDUCTORS", "label": "Semiconductors" }
            ],
            "edges": [
              { "from_node_id": "n1", "to_node_id": "n2", "relationship": "NEGATIVE_DEMAND_IMPACT", "impact_direction": "NEGATIVE", "impact_strength": "HIGH", "rationale": "Lower AI capex reduces chip demand." }
            ]
          },
          "sector_impacts": [
            {
              "omm_sector_id": 4,
              "sector_name": "Technology",
              "omm_subsector_id": 17,
              "omm_subsector_code": "SEMICONDUCTORS",
              "omm_subsector_name": "Semiconductors",
              "impact_direction": "NEGATIVE",
              "impact_strength": "HIGH",
              "opportunity_or_risk": "RISK",
              "time_horizon": "MEDIUM_TERM",
              "rationale": "Lower AI capex reduces chip demand.",
              "monitoring_triggers": ["Hyperscaler capex guidance"]
            }
          ],
          "unverified_claim_paths": null,
          "sources": []
        }
        """;

    [Fact]
    public void ValidateAndParse_ValidPayload_Succeeds()
    {
        var (output, errors) = Call2OutputValidator.ValidateAndParse(ValidCall2Json, WhatIfCall1, ValidSectors);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Single(output.SectorImpacts);
    }

    [Fact]
    public void ValidateAndParse_UnknownSectorId_FailsValidation()
    {
        var badJson = ValidCall2Json.Replace("\"omm_sector_id\": 4", "\"omm_sector_id\": 999");

        var (output, errors) = Call2OutputValidator.ValidateAndParse(badJson, WhatIfCall1, ValidSectors);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("999"));
    }

    [Fact]
    public void ValidateAndParse_InconsistentOpportunityRisk_FailsValidation()
    {
        var badJson = ValidCall2Json.Replace("\"opportunity_or_risk\": \"RISK\"", "\"opportunity_or_risk\": \"OPPORTUNITY\"");

        var (output, errors) = Call2OutputValidator.ValidateAndParse(badJson, WhatIfCall1, ValidSectors);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("inconsistent"));
    }

    [Fact]
    public void ValidateAndParse_RumourWithoutDualPaths_FailsValidation()
    {
        var (output, errors) = Call2OutputValidator.ValidateAndParse(ValidCall2Json, RumourCall1, ValidSectors);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("unverified_claim_paths"));
    }

    [Fact]
    public void ValidateAndParse_NonUnverifiedNonRumourWithDualPaths_FailsValidation()
    {
        var jsonWithClaimPaths = ValidCall2Json.Replace(
            "\"unverified_claim_paths\": null",
            """
            "unverified_claim_paths": {
              "if_claim_is_true": { "summary": "The claim is true.", "sector_impacts": [] },
              "if_claim_is_false_but_believed": { "summary": "The claim is believed despite being false.", "sector_impacts": [] }
            }
            """);

        var (output, errors) = Call2OutputValidator.ValidateAndParse(jsonWithClaimPaths, WhatIfCall1, ValidSectors);

        Assert.Null(output);
        Assert.Contains(errors, error => error.Contains("must be null"));
    }

    [Fact]
    public void ValidateAndParse_FabricatedSourceUrl_FailsValidation()
    {
        var badJson = ValidCall2Json.Replace("\"sources\": []", "\"sources\": [{ \"title\": \"Fake\", \"url\": \"https://fake.example.com\" }]");

        var (output, errors) = Call2OutputValidator.ValidateAndParse(badJson, WhatIfCall1, ValidSectors);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("forbidden"));
    }

    [Fact]
    public async Task AnalyseScenarioAsync_ReusesValidatedScenarioForNormalizedQuestionAndContext()
    {
        var provider = new CountingAiProvider(ValidCall2Json);
        var retrieval = new CrystalBallRetrievalResult(
            "v2.6",
            ValidSectors,
            [],
            [],
            null,
            "NO_PORTFOLIO");
        var service = new ScenarioAnalysisService(
            provider,
            new AiModelCircuitBreaker(
                Options.Create(new CrystalBallAiOptions()),
                TimeProvider.System,
                NullLogger<AiModelCircuitBreaker>.Instance),
            NullLogger<ScenarioAnalysisService>.Instance,
            new InMemoryCrystalBallCache());

        var first = await service.AnalyseScenarioAsync(
            "What if AI capex slows?",
            WhatIfCall1,
            retrieval,
            "first-correlation",
            cancellationToken: TestContext.Current.CancellationToken);
        var second = await service.AnalyseScenarioAsync(
            " WHAT   IF AI CAPEX SLOWS? ",
            WhatIfCall1,
            retrieval,
            "second-correlation",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(1, provider.CallCount);
        Assert.True(second.AiResult.IsCacheHit);
        Assert.Single(second.Output!.SectorImpacts);
    }
}
