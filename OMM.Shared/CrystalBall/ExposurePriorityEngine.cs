namespace OMM.Shared.CrystalBall;

/// <summary>
/// Deterministic OMM backend engine for portfolio weight and exposure priority scoring (CB-201 / CB-202).
/// Formula: ExposurePriorityScore = PortfolioWeight (%) × SensitivityMultiplier.
/// AI never calculates or overrides these values.
/// </summary>
public static class ExposurePriorityEngine
{
    public static string GetDisplayBand(decimal? score)
    {
        if (score is null || score < 0m)
        {
            return "UNKNOWN";
        }

        var roundedScore = Math.Round(score.Value, 1, MidpointRounding.AwayFromZero);
        return roundedScore switch
        {
            <= 0m => "NO_EXPOSURE",
            <= 1m => "LOW",
            <= 3m => "MODERATE",
            <= 6m => "SIGNIFICANT",
            <= 10m => "HIGH",
            _ => "VERY_HIGH"
        };
    }

    public static decimal GetSensitivityMultiplier(string? scenarioSensitivity) =>
        scenarioSensitivity?.Trim().ToUpperInvariant() switch
        {
            "VERY_LOW" => 0.1m,
            "LOW" => 0.3m,
            "MEDIUM" => 0.5m,
            "HIGH" => 0.8m,
            "VERY_HIGH" => 1.0m,
            _ => 0m
        };

    public static IReadOnlyList<CalculatedHoldingExposure> Calculate(
        IReadOnlyList<Call3PortfolioImpact> aiImpacts,
        CrystalBallPortfolioSnapshot snapshot)
    {
        var tokenMap = snapshot.Holdings.ToDictionary(h => h.HoldingToken, StringComparer.Ordinal);
        var results = new List<CalculatedHoldingExposure>(aiImpacts.Count);

        foreach (var impact in aiImpacts)
        {
            if (!tokenMap.TryGetValue(impact.HoldingToken, out var holding))
            {
                continue;
            }

            var multiplier = GetSensitivityMultiplier(impact.ScenarioSensitivity);
            var score = Math.Round(holding.ExactWeightPct * multiplier, 4, MidpointRounding.AwayFromZero);

            results.Add(new CalculatedHoldingExposure(
                Holding: holding,
                AiImpact: impact,
                PortfolioWeightPct: holding.ExactWeightPct,
                SensitivityMultiplier: multiplier,
                ExposurePriorityScore: score));
        }

        return
        [
            .. results
            .OrderByDescending(r => r.ExposurePriorityScore)
            .ThenByDescending(r => r.PortfolioWeightPct)
        ];
    }
}
