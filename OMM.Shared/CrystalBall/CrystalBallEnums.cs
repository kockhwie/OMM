namespace OMM.Shared.CrystalBall;

/// <summary>
/// Job lifecycle states for <c>crystal_ball_analyses.status</c>.
/// </summary>
public enum CrystalBallJobStatus
{
    QUEUED,
    VALIDATING_MEMBER,
    CHECKING_BUDGET,
    INTERPRETING_QUESTION,
    AWAITING_MEMBER_CLARIFICATION,
    RETRIEVING_CONTEXT,
    MAPPING_SECTORS,
    ANALYSING_SCENARIO,
    VALIDATING_SCENARIO_RESULT,
    PREPARING_PORTFOLIO_CONTEXT,
    ANALYSING_PORTFOLIO,
    VALIDATING_PORTFOLIO_RESULT,
    CALCULATING_EXPOSURE,
    COMPLETED,
    PARTIALLY_COMPLETED,
    FAILED_VALIDATION,
    FAILED_AI_PROVIDER_UNAVAILABLE,
    FAILED_AI_OUTPUT_INVALID,
    FAILED_DATABASE_UNAVAILABLE,
    FAILED_EXTERNAL_DATA_UNAVAILABLE,
    FAILED_BUDGET_EXCEEDED,
    FAILED_RATE_LIMITED,
    CANCELLED_BY_USER
}

/// <summary>
/// Per-stage completion states stored in <c>crystal_ball_analyses.stage_states</c>.
/// </summary>
public enum CrystalBallStageState
{
    STAGE_1_COMPLETE,
    STAGE_2_COMPLETE,
    STAGE_2_FAILED,
    STAGE_3_COMPLETE,
    STAGE_3_SKIPPED,
    STAGE_3_FAILED
}

public enum ImpactDirection
{
    POSITIVE,
    NEGATIVE,
    MIXED,
    NEUTRAL,
    INSUFFICIENT_INFORMATION
}

public enum OpportunityOrRisk
{
    OPPORTUNITY,
    RISK,
    MIXED,
    NEUTRAL,
    INSUFFICIENT_INFORMATION
}

public enum ScenarioSensitivity
{
    VERY_LOW,
    LOW,
    MEDIUM,
    HIGH,
    VERY_HIGH
}

public enum AssetIdentifierType
{
    BURSA_TICKER,
    US_TICKER,
    ETF_TICKER,
    UNIT_TRUST_CODE,
    REIT_TICKER,
    CRYPTO_SYMBOL,
    GOLD_ACCOUNT,
    PHYSICAL_GOLD,
    SILVER_ACCOUNT,
    PHYSICAL_SILVER,
    PROPERTY_ID,
    CASH_ACCOUNT,
    EPF_ACCOUNT,
    PRS_ACCOUNT,
    BOND_ISIN,
    OTHER
}
