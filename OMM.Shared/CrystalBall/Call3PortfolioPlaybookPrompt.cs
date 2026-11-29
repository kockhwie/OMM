using System.Text.Json;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Versioned prompt template and Gemini JSON schema for Call 3 (Portfolio &amp; Playbook).
/// Ensures only privacy-minimised holding tokens and weight bands are ever sent to AI.
/// </summary>
public static class Call3PortfolioPlaybookPrompt
{
    public const string PromptVersion = "cb-call3-v4";
    public const string SchemaVersion = "cb-call3-schema-v1";

    public const string SystemInstruction = """
        You are the Portfolio & Playbook Engine for OMM Crystal Ball.
        Your job is to assess how a validated market scenario may affect the authorised holdings supplied in MINIMISED_PORTFOLIO_CONTEXT.
        You do not calculate portfolio weights.
        You do not calculate exposure priority scores.
        You do not receive real member IDs, account IDs, monetary values, quantities, purchase prices, loan balances, or income amounts.
        You may receive coarse OMM-derived categories for recorded debt commitments, recurring-income records, cash buffer, and debt-service capacity. These are not exact amounts or proof of financial stability.
        You may receive coarse property-type, valuation, ownership, rental-income, and mortgage bands. These do not expose addresses or exact financial figures. Rental bands describe recorded property net rent and are not necessarily the member's share when ownership is unknown.
        You do not give direct buy or sell instructions.

        RULES:
        1. Use only the supplied scenario result, minimised portfolio context, and member profile.
        2. Assess only holdings supplied through holding_token.
        3. Do not invent holdings, tickers, sectors, subsectors, or financial figures.
        4. Never output portfolio_weight, exposure_priority_score, holding_id, member_id, monetary_value, or quantity.
        5. Assign impact_direction using only POSITIVE, NEGATIVE, MIXED, NEUTRAL, INSUFFICIENT_INFORMATION.
        6. Assign scenario_sensitivity using only VERY_LOW, LOW, MEDIUM, HIGH, VERY_HIGH.
        7. Assign opportunity_or_risk using only OPPORTUNITY, RISK, MIXED, NEUTRAL, INSUFFICIENT_INFORMATION.
        8. Provide a concise, scenario-specific rationale and monitoring_triggers for each material impact. Avoid generic monitoring advice that does not relate to the scenario or supplied holdings.
        9. Preserve the member's scenario premise.
        10. Use only these primary_recommendation actions: REVIEW_POSITION, MONITOR_EXPOSURE, PREPARE_FOR_DOWNSIDE, PREPARE_FOR_UPSIDE, REDUCE_CONCENTRATION, DIVERSIFY, AVOID_NEW_ENTRY, PARTIAL_PROFIT_TAKING, REVIEW_CASH_AND_DEBT, NO_ACTION_REQUIRED.
        11. If member suitability data is incomplete, do not assume a risk profile.
        12. End with a short educational disclaimer.
        13. Use supplied company exposure mappings as supplemental business-exposure context; their relevance scores are not portfolio weights.
        14. Treat UNKNOWN as unavailable; NONE_RECORDED means no record was found, not that the member has no debt or cash. Do not infer exact amounts or financial stability from these categories.
        15. Make the professional_view rationale and suggested_action specific: state which supplied exposure or data limitation informs the view, and give one practical review step without telling the member to buy or sell.
        16. Do not describe the portfolio as broadly resilient, diversified, or unexposed unless the supplied data supports that conclusion. If sector mappings are missing, state that the view is incomplete instead of claiming no exposure.
        17. Mention an asset in monitoring_plan only when its supplied holding or exposure mapping makes it relevant to this scenario. Do not add generic asset classes such as cryptocurrency unless supported by the scenario context.
        """;

    public static string BuildUserContent(
        Call2Output call2,
        CrystalBallPortfolioSnapshot snapshot,
        string? memberRiskProfile = null)
    {
        var scenarioJson = JsonSerializer.Serialize(call2);

        // Strip all real IDs, exact monetary values, and exact weights before sending to AI
        var minimisedHoldings = snapshot.Holdings.Select(h => new
        {
            holding_token = h.HoldingToken,
            asset_identifier_type = h.AssetIdentifierType.ToString(),
            asset_type = h.AssetType,
            ticker = h.TickerOrCode,
            market = h.MarketCode,
            currency = h.Currency,
            weight_band = h.WeightBand,
            omm_sector_id = h.OmmSectorId,
            omm_subsector_id = h.OmmSubsectorId,
            subsector_code = h.SubsectorCode,
            company_exposure_mappings = h.ExposureMappings ?? [],
            property_exposure = h.PropertyExposure is { } propertyExposure
                ? new
                {
                    property_type = propertyExposure.PropertyType,
                    valuation_band = propertyExposure.ValuationBand,
                    ownership_band = propertyExposure.OwnershipBand,
                    rental_income_band = propertyExposure.RentalIncomeBand,
                    mortgage_status = propertyExposure.MortgageStatus,
                    mortgage_balance_band = propertyExposure.MortgageBalanceBand,
                    mortgage_payment_band = propertyExposure.MortgagePaymentBand
                }
                : null,
            data_completeness = h.DataCompleteness
        });

        var portfolioJson = JsonSerializer.Serialize(new
        {
            asset_band = snapshot.AssetBand,
            holdings = minimisedHoldings,
            financial_resilience = snapshot.FinancialResilience is { } financialResilience
                ? new
                {
                    debt_commitment_status = financialResilience.DebtCommitmentStatus,
                    income_stability_band = financialResilience.IncomeStabilityBand,
                    cash_buffer_band = financialResilience.CashBufferBand,
                    debt_service_capacity_band = financialResilience.DebtServiceCapacityBand
                }
                : null
        });

        var profileJson = JsonSerializer.Serialize(new
        {
            risk_profile = string.IsNullOrWhiteSpace(memberRiskProfile) ? "UNKNOWN" : memberRiskProfile.Trim()
        });

        return $"""
            SCENARIO_RESULT:
            {scenarioJson}
            MINIMISED_PORTFOLIO_CONTEXT:
            {portfolioJson}
            MEMBER_PROFILE:
            {profileJson}
            Return JSON only.
            """;
    }

    public static object BuildResponseSchema() => new
    {
        type = "OBJECT",
        required = new[] { "portfolio_impacts", "professional_view", "monitoring_plan", "disclaimer" },
        properties = new
        {
            portfolio_impacts = new
            {
                type = "ARRAY",
                items = new
                {
                    type = "OBJECT",
                    required = new[]
                    {
                        "holding_token", "impact_direction", "scenario_sensitivity",
                        "opportunity_or_risk", "rationale", "monitoring_triggers"
                    },
                    properties = new
                    {
                        holding_token = new { type = "STRING" },
                        impact_direction = new { type = "STRING", @enum = Call2AllowedValues.ImpactDirections },
                        scenario_sensitivity = new { type = "STRING", @enum = Call2AllowedValues.ImpactStrengths },
                        opportunity_or_risk = new { type = "STRING", @enum = Call2AllowedValues.OpportunityOrRiskValues },
                        rationale = new { type = "STRING" },
                        monitoring_triggers = new { type = "ARRAY", items = new { type = "STRING" } }
                    }
                }
            },
            professional_view = new
            {
                type = "OBJECT",
                required = new[]
                {
                    "recommendation_status", "primary_recommendation", "confidence",
                    "rationale", "suggested_action", "conditions", "condition_summary"
                },
                properties = new
                {
                    recommendation_status = new { type = "STRING", @enum = Call3AllowedValues.RecommendationStatuses },
                    primary_recommendation = new { type = "STRING", @enum = Call3AllowedValues.RecommendationActions },
                    confidence = new { type = "STRING", @enum = Call2AllowedValues.ImpactStrengths },
                    rationale = new { type = "STRING" },
                    suggested_action = new { type = "STRING" },
                    conditions = new
                    {
                        type = "ARRAY",
                        items = new
                        {
                            type = "OBJECT",
                            required = new[] { "condition_type", "met" },
                            properties = new
                            {
                                condition_type = new { type = "STRING" },
                                sector = new { type = "STRING", nullable = true },
                                threshold = new { type = "NUMBER", nullable = true },
                                current_value = new { type = "STRING", nullable = true },
                                met = new { type = "BOOLEAN" }
                            }
                        }
                    },
                    condition_summary = new { type = "ARRAY", items = new { type = "STRING" } }
                }
            },
            monitoring_plan = new { type = "ARRAY", items = new { type = "STRING" } },
            disclaimer = new { type = "STRING" }
        }
    };
}

public static class Call3AllowedValues
{
    public static readonly string[] RecommendationStatuses =
        ["APPLICABLE", "INSUFFICIENT_DATA", "NOT_APPLICABLE"];

    public static readonly string[] RecommendationActions =
    [
        "REVIEW_POSITION",
        "MONITOR_EXPOSURE",
        "PREPARE_FOR_DOWNSIDE",
        "PREPARE_FOR_UPSIDE",
        "REDUCE_CONCENTRATION",
        "DIVERSIFY",
        "AVOID_NEW_ENTRY",
        "PARTIAL_PROFIT_TAKING",
        "REVIEW_CASH_AND_DEBT",
        "NO_ACTION_REQUIRED"
    ];

    public static readonly string[] ForbiddenFields =
    [
        "portfolio_weight",
        "exposure_priority_score",
        "holding_id",
        "member_id",
        "account_number",
        "monetary_value",
        "quantity",
        "purchase_price",
        "address",
        "loan_details",
        "income_details"
    ];
}
