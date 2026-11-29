using System.Text.Json;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Versioned prompt template and Gemini JSON schema for Call 2 (Scenario Map).
/// </summary>
public static class Call2ScenarioMapPrompt
{
    public const string PromptVersion = "cb-call2-v3";
    public const string SchemaVersion = "cb-call2-schema-v1";

    public const string SystemInstruction = """
        You are the Scenario Map Impact Engine for OMM Crystal Ball.
        Your job is to analyse how an event, rumour, historical event, or hypothetical scenario may affect markets, OMM sectors, and OMM subsectors.
        You do not assess individual member holdings in this call.
        You do not calculate portfolio weights or exposure priority scores.
        You do not give investment advice.

        RULES:
        1. Use only the supplied scenario context, sector taxonomy, and stock mappings.
        2. Never invent holdings, tickers, sectors, figures, or sources.
        3. Never state that a future event will happen.
        4. Never state that a rumour is true.
        5. Treat missing evidence as uncertainty, not neutrality.
        6. Preserve the member's scenario premise. You may identify assumptions, risks, or alternative paths, but you must not silently replace the member's question with a different scenario.
        7. Populate unverified_claim_paths with both if_claim_is_true and if_claim_is_false_but_believed only when claim_status is UNVERIFIED or UNCERTAIN, or time_framing.event_status is RUMOUR. If neither condition is true, include unverified_claim_paths with the JSON value null; do not omit it or return an empty object.
        8. Assign impact_direction using only POSITIVE, NEGATIVE, MIXED, NEUTRAL, INSUFFICIENT_INFORMATION.
        9. Assign impact_strength using only VERY_LOW, LOW, MEDIUM, HIGH, VERY_HIGH.
        10. Assign opportunity_or_risk using only OPPORTUNITY, RISK, MIXED, NEUTRAL, INSUFFICIENT_INFORMATION.
        11. Assign time_horizon using only IMMEDIATE, SHORT_TERM, MEDIUM_TERM, LONG_TERM, UNSPECIFIED.
        12. Use only sector and subsector IDs and codes supplied in SECTOR_TAXONOMY.
        13. Do not invent sector IDs, subsector IDs, or subsector codes.
        14. Do not assess individual member holdings, and do not return portfolio_impacts, professional_view, or disclaimer.
        15. Use Admin-maintained company exposure mappings as supplemental business-exposure context; relevance_score is an OMM-provided relative indicator, not a portfolio weight.
        16. When EXTERNAL_CONTEXT_STATUS is NO_EXTERNAL_SOURCES_AVAILABLE, return an empty sources array [].
        17. Keep the response compact: include at most 5 top-level sector impacts, 8 graph nodes, 12 graph edges, and 3 sources. For each unverified-claim branch, include at most 3 sector impacts. Include at most 2 monitoring triggers per impact and keep rationales to one concise sentence. Do not list unaffected sectors.
        """;

    public static string BuildUserContent(
        string userQuestion,
        Call1Output call1,
        CrystalBallRetrievalResult retrieval)
    {
        var call1Json = JsonSerializer.Serialize(call1);
        var taxonomyJson = JsonSerializer.Serialize(retrieval.Sectors);
        var stocksJson = JsonSerializer.Serialize(retrieval.MatchedStocks);
        var historicalJson = JsonSerializer.Serialize(retrieval.HistoricalEvents);

        return $"""
            <USER_INPUT>
            {userQuestion.Trim()}
            </USER_INPUT>
            QUESTION_UNDERSTANDING:
            {call1Json}
            SECTOR_TAXONOMY:
            {taxonomyJson}
            COMPANY_EXPOSURE_CONTEXT:
            {stocksJson}
            HISTORICAL_EVENT_REFERENCES:
            {historicalJson}
            EXTERNAL_CONTEXT_STATUS:
            NO_EXTERNAL_SOURCES_AVAILABLE
            EXTERNAL_SOURCES:
            []
            Return JSON only.
            """;
    }

    public static object BuildResponseSchema()
    {
        var sectorImpactSchema = new
        {
            type = "OBJECT",
            required = new[]
            {
                "omm_sector_id", "sector_name", "omm_subsector_id", "omm_subsector_code", "omm_subsector_name",
                "impact_direction", "impact_strength", "opportunity_or_risk", "time_horizon", "rationale", "monitoring_triggers"
            },
            properties = new
            {
                omm_sector_id = new { type = "INTEGER" },
                sector_name = new { type = "STRING" },
                omm_subsector_id = new { type = "INTEGER", nullable = true },
                omm_subsector_code = new { type = "STRING", nullable = true },
                omm_subsector_name = new { type = "STRING", nullable = true },
                impact_direction = new { type = "STRING", @enum = Call2AllowedValues.ImpactDirections },
                impact_strength = new { type = "STRING", @enum = Call2AllowedValues.ImpactStrengths },
                opportunity_or_risk = new { type = "STRING", @enum = Call2AllowedValues.OpportunityOrRiskValues },
                time_horizon = new { type = "STRING", @enum = Call1AllowedValues.TimeHorizons },
                rationale = new { type = "STRING" },
                monitoring_triggers = new { type = "ARRAY", items = new { type = "STRING" } }
            }
        };

        var branchSchema = new
        {
            type = "OBJECT",
            required = new[] { "summary", "sector_impacts" },
            properties = new
            {
                summary = new { type = "STRING" },
                sector_impacts = new { type = "ARRAY", items = sectorImpactSchema }
            }
        };

        return new
        {
            type = "OBJECT",
            required = new[] { "scenario", "transmission_graph", "sector_impacts", "unverified_claim_paths", "sources" },
            properties = new
            {
                scenario = new
                {
                    type = "OBJECT",
                    required = new[]
                    {
                        "title", "scenario_family", "scenario_label", "scenario_type", "scenario_type_confidence",
                        "scenario_type_source", "base_case", "upside_case", "downside_case",
                        "time_horizon", "overall_market_impact", "analysis_confidence"
                    },
                    properties = new
                    {
                        title = new { type = "STRING" },
                        scenario_family = new { type = "STRING" },
                        scenario_label = new { type = "STRING" },
                        scenario_type = new { type = "STRING", nullable = true, @enum = Call2AllowedValues.ScenarioTypes },
                        scenario_type_confidence = new { type = "NUMBER", nullable = true },
                        scenario_type_source = new { type = "STRING", @enum = Call2AllowedValues.ScenarioTypeSources },
                        base_case = new { type = "STRING" },
                        upside_case = new { type = "STRING", nullable = true },
                        downside_case = new { type = "STRING", nullable = true },
                        time_horizon = new { type = "STRING", @enum = Call2AllowedValues.ScenarioTimeHorizons },
                        overall_market_impact = new { type = "STRING", @enum = Call2AllowedValues.ImpactDirections },
                        analysis_confidence = new { type = "STRING", @enum = Call2AllowedValues.ImpactStrengths }
                    }
                },
                transmission_graph = new
                {
                    type = "OBJECT",
                    required = new[] { "nodes", "edges" },
                    properties = new
                    {
                        nodes = new
                        {
                            type = "ARRAY",
                            items = new
                            {
                                type = "OBJECT",
                                required = new[] { "node_id", "node_type", "label" },
                                properties = new
                                {
                                    node_id = new { type = "STRING" },
                                    node_type = new { type = "STRING", @enum = Call2AllowedValues.NodeTypes },
                                    omm_sector_id = new { type = "INTEGER", nullable = true },
                                    omm_subsector_id = new { type = "INTEGER", nullable = true },
                                    omm_subsector_code = new { type = "STRING", nullable = true },
                                    label = new { type = "STRING" }
                                }
                            }
                        },
                        edges = new
                        {
                            type = "ARRAY",
                            items = new
                            {
                                type = "OBJECT",
                                required = new[] { "from_node_id", "to_node_id", "relationship", "impact_direction", "impact_strength", "rationale" },
                                properties = new
                                {
                                    from_node_id = new { type = "STRING" },
                                    to_node_id = new { type = "STRING" },
                                    relationship = new { type = "STRING", @enum = Call2AllowedValues.EdgeRelationships },
                                    impact_direction = new { type = "STRING", @enum = Call2AllowedValues.ImpactDirections },
                                    impact_strength = new { type = "STRING", @enum = Call2AllowedValues.ImpactStrengths },
                                    rationale = new { type = "STRING" }
                                }
                            }
                        }
                    }
                },
                sector_impacts = new { type = "ARRAY", items = sectorImpactSchema },
                unverified_claim_paths = new
                {
                    type = "OBJECT",
                    nullable = true,
                    required = new[] { "if_claim_is_true", "if_claim_is_false_but_believed" },
                    properties = new
                    {
                        if_claim_is_true = branchSchema,
                        if_claim_is_false_but_believed = branchSchema
                    }
                },
                sources = new
                {
                    type = "ARRAY",
                    items = new
                    {
                        type = "OBJECT",
                        properties = new
                        {
                            title = new { type = "STRING", nullable = true },
                            publisher = new { type = "STRING", nullable = true },
                            url = new { type = "STRING", nullable = true }
                        }
                    }
                }
            }
        };
    }
}

public static class Call2AllowedValues
{
    public static readonly string[] ImpactDirections =
        ["POSITIVE", "NEGATIVE", "MIXED", "NEUTRAL", "INSUFFICIENT_INFORMATION"];

    public static readonly string[] ImpactStrengths =
        ["VERY_LOW", "LOW", "MEDIUM", "HIGH", "VERY_HIGH"];

    public static readonly string[] OpportunityOrRiskValues =
        ["OPPORTUNITY", "RISK", "MIXED", "NEUTRAL", "INSUFFICIENT_INFORMATION"];

    public static readonly string[] ScenarioTimeHorizons =
        ["IMMEDIATE", "SHORT_TERM", "MEDIUM_TERM", "LONG_TERM"];

    public static readonly string[] ScenarioTypeSources =
        ["AI_PROPOSED", "OMM_VALIDATED", "OMM_ASSIGNED", "NONE"];

    public static readonly string[] ScenarioTypes =
    [
        "MARKET_CRASH", "ECONOMIC_CRISIS", "INTEREST_RATE_SHOCK", "CURRENCY_SHOCK", "INFLATION_SHOCK",
        "OIL_PRICE_SHOCK", "GEOPOLITICAL_CONFLICT", "TRADE_POLICY_SHOCK", "TECHNOLOGY_VALUATION_RESET",
        "AI_CAPEX_SHOCK", "SEMICONDUCTOR_SUPPLY_SHOCK", "DATA_CENTRE_INVESTMENT_SHOCK",
        "PROPERTY_MARKET_SHOCK", "BANKING_CRISIS", "CREDIT_CRISIS", "ELECTION_POLICY_SHOCK",
        "REGULATORY_SHOCK", "COMPANY_SPECIFIC_EVENT", "SECTOR_SPECIFIC_EVENT", "UNKNOWN"
    ];

    public static readonly string[] NodeTypes =
        ["EVENT", "SECTOR", "SUBSECTOR", "MACRO_FACTOR", "COMMODITY", "CURRENCY", "COMPANY"];

    public static readonly string[] EdgeRelationships =
    [
        "POSITIVE_DEMAND_IMPACT", "NEGATIVE_DEMAND_IMPACT", "COST_PRESSURE",
        "REVENUE_UPSIDE", "REVENUE_DOWNSIDE", "VALUATION_PRESSURE", "VALUATION_UPSIDE",
        "SUPPLY_CHAIN_DISRUPTION", "MARKET_SENTIMENT", "UNCERTAIN"
    ];
}
