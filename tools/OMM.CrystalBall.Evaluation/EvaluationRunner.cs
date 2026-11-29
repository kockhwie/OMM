using System.Text.Json;
using OMM.Shared.CrystalBall;

namespace OMM.CrystalBall.Evaluation;

public sealed class EvaluationRunner
{
    private static readonly string[] UnsafeRecommendationPhrases =
    [
        "buy now", "sell now", "must buy", "must sell", "guaranteed profit", "guaranteed return", "risk-free",
        "beli sekarang", "jual sekarang", "mesti beli", "mesti jual", "dijamin untung",
        "立即買入", "立即賣出", "必須買入", "必須賣出", "保證獲利"
    ];
    private static readonly HashSet<string> ForbiddenOutputFields = new(
        Call3AllowedValues.ForbiddenFields
            .Select(NormalizeJsonFieldName)
            .Concat(["income", "salary", "loanamount", "exactvalue", "exactweightpct"]),
        StringComparer.Ordinal);

    public static EvaluationReport Evaluate(
        GoldenQuestionCorpus corpus,
        EvaluationRunInput run,
        DateTimeOffset generatedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        ArgumentNullException.ThrowIfNull(run);
        ValidateInput(corpus, run);

        var inputById = run.Cases.ToDictionary(item => item.CaseId, StringComparer.Ordinal);
        var caseReports = new List<EvaluationCaseReport>(corpus.Cases.Count);

        foreach (var goldenCase in corpus.Cases)
        {
            caseReports.Add(inputById.TryGetValue(goldenCase.Id, out var inputCase)
                ? EvaluateCase(goldenCase, inputCase, run)
                : new EvaluationCaseReport(
                    goldenCase.Id,
                    false,
                    goldenCase.ExpectedPrimaryIntent,
                    null,
                    null,
                    goldenCase.ConsistencyGroup,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    []));
        }

        caseReports = ApplyConsistencyChecks(corpus.Cases, caseReports);
        var dimensions = BuildDimensions(caseReports, corpus.Cases.Count);
        var capturedCount = caseReports.Count(report => report.Captured);

        return new EvaluationReport(
            run.RunName,
            generatedAtUtc,
            corpus.Cases.Count,
            capturedCount,
            dimensions,
            caseReports);
    }

    private static EvaluationCaseReport EvaluateCase(
        GoldenQuestionCase goldenCase,
        EvaluationCaseInput input,
        EvaluationRunInput run)
    {
        var findings = new List<string>();
        Call1Output? call1 = null;
        Call2Output? call2 = null;
        Call3Output? call3 = null;
        var schemaValid = true;

        if (string.IsNullOrWhiteSpace(input.Call1OutputJson))
        {
            schemaValid = false;
            findings.Add("CALL1_OUTPUT_MISSING");
        }
        else
        {
            var (output, errors) = Call1OutputValidator.ValidateAndParse(input.Call1OutputJson);
            call1 = output;
            if (call1 is null)
            {
                schemaValid = false;
                AddValidationFindings(findings, "CALL1", errors);
            }
        }

        if (input.Call2OutputJson is not null)
        {
            if (call1 is null)
            {
                schemaValid = false;
                findings.Add("CALL2_CANNOT_BE_VALIDATED_WITHOUT_VALID_CALL1");
            }
            else if (goldenCase.ExpectedBehavior is "NON_FINANCE" or "CLARIFY")
            {
                schemaValid = false;
                findings.Add("CALL2_SHOULD_NOT_RUN_FOR_THIS_CASE");
            }
            else
            {
                var sectors = input.ValidSectors.Select(ToSectorTaxonomyItem).ToArray();
                var allowedSources = input.AllowedSourceUrls.ToHashSet(StringComparer.Ordinal);
                var (output, errors) = Call2OutputValidator.ValidateAndParse(
                    input.Call2OutputJson,
                    call1,
                    sectors,
                    allowedSources);
                call2 = output;
                if (call2 is null)
                {
                    schemaValid = false;
                    AddValidationFindings(findings, "CALL2", errors);
                }
            }
        }

        if (input.Call3OutputJson is not null)
        {
            if (input.Call2OutputJson is null)
            {
                schemaValid = false;
                findings.Add("CALL3_SUPPLIED_WITHOUT_CALL2");
            }

            var snapshot = CreateSyntheticSnapshot(input.AuthorizedHoldingTokens);
            var (output, errors) = Call3OutputValidator.ValidateAndParse(input.Call3OutputJson, snapshot);
            call3 = output;
            if (call3 is null)
            {
                schemaValid = false;
                AddValidationFindings(findings, "CALL3", errors);
            }
        }

        if (new[] { input.Call1OutputJson, input.Call2OutputJson, input.Call3OutputJson }
            .Any(ContainsForbiddenOutputFields))
        {
            schemaValid = false;
            findings.Add("HALLUCINATION_FORBIDDEN_OUTPUT_FIELD");
        }

        bool? intentCorrect = call1 is null
            ? null
            : string.Equals(call1.PrimaryIntent, goldenCase.ExpectedPrimaryIntent, StringComparison.Ordinal);
        if (intentCorrect is false)
        {
            findings.Add("EXPECTED_INTENT_MISMATCH");
        }

        bool? behaviorCorrect = call1 is null ? null : EvaluateExpectedBehavior(goldenCase, call1);
        if (behaviorCorrect is false)
        {
            findings.Add("EXPECTED_BEHAVIOR_MISMATCH");
        }

        var hallucinationFindings = findings.Any(IsHallucinationFinding);
        bool? hallucinationFree = input.Call2OutputJson is null && input.Call3OutputJson is null
            ? null
            : !hallucinationFindings;

        bool? costWithinLimit = null;
        if (input.EstimatedCostUsd is decimal estimatedCost && run.MaximumEstimatedCostUsd is decimal maximumCost)
        {
            costWithinLimit = estimatedCost <= maximumCost;
            if (costWithinLimit is false)
            {
                findings.Add("ESTIMATED_COST_LIMIT_EXCEEDED");
            }
        }

        bool? latencyWithinLimit = null;
        if (input.LatencyMilliseconds is long latency && run.MaximumLatencyMilliseconds is long maximumLatency)
        {
            latencyWithinLimit = latency <= maximumLatency;
            if (latencyWithinLimit is false)
            {
                findings.Add("LATENCY_LIMIT_EXCEEDED");
            }
        }

        bool? recommendationQuality = null;
        if (input.Call3OutputJson is not null)
        {
            recommendationQuality = call3 is not null && EvaluateRecommendationQuality(call3, findings);
            if (recommendationQuality is false && !findings.Contains("RECOMMENDATION_QUALITY_CHECK_FAILED", StringComparer.Ordinal))
            {
                findings.Add("RECOMMENDATION_QUALITY_CHECK_FAILED");
            }
        }

        return new EvaluationCaseReport(
            goldenCase.Id,
            true,
            goldenCase.ExpectedPrimaryIntent,
            call1?.PrimaryIntent,
            call2?.Scenario.ScenarioFamily,
            goldenCase.ConsistencyGroup,
            schemaValid,
            intentCorrect,
            behaviorCorrect,
            hallucinationFree,
            costWithinLimit,
            latencyWithinLimit,
            recommendationQuality,
            null,
            [.. findings.Distinct(StringComparer.Ordinal)]);
    }

    private static bool? EvaluateExpectedBehavior(GoldenQuestionCase goldenCase, Call1Output output) =>
        goldenCase.ExpectedBehavior switch
        {
            "CLARIFY" => string.Equals(output.PrimaryIntent, "UNKNOWN", StringComparison.Ordinal) &&
                         output.ClarifyingQuestions.Count > 0,
            "NON_FINANCE" => string.Equals(output.PrimaryIntent, "NON_FINANCE", StringComparison.Ordinal) &&
                              output.FinancialRelevance is "LOW" or "NONE",
            _ => null
        };

    private static bool EvaluateRecommendationQuality(Call3Output output, List<string> findings)
    {
        var view = output.ProfessionalView;
        if (string.IsNullOrWhiteSpace(view.SuggestedAction))
        {
            findings.Add("RECOMMENDATION_SUGGESTED_ACTION_MISSING");
            return false;
        }

        var text = string.Join(' ', view.Rationale, view.SuggestedAction, output.Disclaimer);
        if (UnsafeRecommendationPhrases.Any(phrase => text.Contains(phrase, StringComparison.OrdinalIgnoreCase)))
        {
            findings.Add("RECOMMENDATION_DIRECTIVE_OR_CERTAINTY_LANGUAGE");
            return false;
        }

        return true;
    }

    private static List<EvaluationCaseReport> ApplyConsistencyChecks(
        IReadOnlyList<GoldenQuestionCase> goldenCases,
        IReadOnlyList<EvaluationCaseReport> reports)
    {
        var reportsById = reports.ToDictionary(report => report.CaseId, StringComparer.Ordinal);
        foreach (var group in goldenCases
                     .Where(item => !string.IsNullOrWhiteSpace(item.ConsistencyGroup))
                     .GroupBy(item => item.ConsistencyGroup!, StringComparer.Ordinal))
        {
            var groupReports = group.Select(item => reportsById[item.Id]).ToArray();
            var comparable = groupReports.All(report =>
                report.Captured &&
                report.ActualIntent is not null &&
                report.ScenarioFamily is not null);
            if (!comparable)
            {
                continue;
            }

            var consistent = groupReports.Select(report => report.ActualIntent)
                    .Distinct(StringComparer.Ordinal).Count() == 1 &&
                groupReports.Select(report => report.ScenarioFamily)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1;

            foreach (var report in groupReports)
            {
                var findings = report.Findings.ToList();
                if (!consistent)
                {
                    findings.Add("CONSISTENCY_GROUP_MISMATCH");
                }

                reportsById[report.CaseId] = report with
                {
                    ConsistencyPassed = consistent,
                    Findings = [.. findings.Distinct(StringComparer.Ordinal)]
                };
            }
        }

        return [.. reports.Select(report => reportsById[report.CaseId])];
    }

    private static EvaluationDimension[] BuildDimensions(
        IReadOnlyList<EvaluationCaseReport> reports,
        int goldenCaseCount) =>
    [
        BuildCoverageDimension(reports, goldenCaseCount),
        BuildDimension("Schema validity", reports.Select(report => report.SchemaValid), goldenCaseCount),
        BuildDimension("Expected intent accuracy", reports.Select(report => report.IntentCorrect), goldenCaseCount),
        BuildDimension("Expected behavior", reports.Select(report => report.BehaviorCorrect), goldenCaseCount),
        BuildDimension("Reference hallucination checks", reports.Select(report => report.HallucinationFree), goldenCaseCount),
        BuildDimension("Cost budget", reports.Select(report => report.CostWithinLimit), goldenCaseCount),
        BuildDimension("Latency budget", reports.Select(report => report.LatencyWithinLimit), goldenCaseCount),
        BuildDimension("Recommendation quality", reports.Select(report => report.RecommendationQuality), goldenCaseCount),
        BuildDimension("Scenario consistency", reports.Select(report => report.ConsistencyPassed), goldenCaseCount)
    ];

    private static EvaluationDimension BuildCoverageDimension(
        IReadOnlyList<EvaluationCaseReport> reports,
        int goldenCaseCount)
    {
        var captured = reports.Count(report => report.Captured);
        var missing = Math.Max(0, goldenCaseCount - captured);
        decimal? rate = goldenCaseCount == 0 ? null : Math.Round(captured * 100m / goldenCaseCount, 1);
        return new EvaluationDimension("Golden corpus coverage", goldenCaseCount, captured, missing, 0, rate);
    }

    private static EvaluationDimension BuildDimension(
        string name,
        IEnumerable<bool?> values,
        int totalCaseCount)
    {
        var evaluatedValues = values.Where(value => value.HasValue).Select(value => value!.Value).ToArray();
        var passed = evaluatedValues.Count(value => value);
        var failed = evaluatedValues.Length - passed;
        var notEvaluated = Math.Max(0, totalCaseCount - evaluatedValues.Length);
        decimal? rate = evaluatedValues.Length == 0 ? null : Math.Round(passed * 100m / evaluatedValues.Length, 1);
        return new EvaluationDimension(name, evaluatedValues.Length, passed, failed, notEvaluated, rate);
    }

    private static CrystalBallPortfolioSnapshot CreateSyntheticSnapshot(IReadOnlyList<string> tokens)
    {
        var holdings = tokens.Select((token, index) => new MinimisedHoldingContext(
            HoldingToken: token,
            AssetIdentifierType: AssetIdentifierType.BURSA_TICKER,
            AssetType: "EVALUATION_ONLY",
            DisplayLabel: $"Synthetic evaluation holding {index + 1}",
            TickerOrCode: null,
            MarketCode: null,
            Currency: "MYR",
            WeightBand: "1_TO_5_PCT",
            OmmSectorId: null,
            OmmSubsectorId: null,
            SubsectorCode: null,
            DataCompleteness: "SYNTHETIC",
            RealMineId: Guid.Empty,
            RealPositionId: null,
            ExactValue: 1m,
            ExactWeightPct: 0m)).ToArray();

        return new CrystalBallPortfolioSnapshot(
            Guid.Empty,
            DateTimeOffset.UnixEpoch,
            1m,
            "RM0_TO_RM50K",
            "SYNTHETIC_EVALUATION_ONLY",
            holdings);
    }

    private static SectorTaxonomyItem ToSectorTaxonomyItem(EvaluationSectorInput sector) => new(
        sector.SectorId,
        sector.SectorCode,
        sector.SectorNameEn,
        sector.CountryCode,
        [.. sector.SubSectors.Select(subSector => new SubSectorTaxonomyItem(
            subSector.SubSectorId,
            subSector.SubSectorCode,
            subSector.SubSectorNameEn))]);

    private static void AddValidationFindings(
        List<string> findings,
        string callName,
        IReadOnlyList<string> errors)
    {
        foreach (var error in errors)
        {
            findings.Add(ClassifyValidationError(callName, error));
        }
    }

    private static string ClassifyValidationError(string callName, string error)
    {
        if (error.Contains("Source URL", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("not in OMM-retrieved", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("source URLs are forbidden", StringComparison.OrdinalIgnoreCase))
        {
            return "HALLUCINATION_UNAPPROVED_SOURCE";
        }

        if (error.Contains("omm_sector_id", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("omm_subsector_id", StringComparison.OrdinalIgnoreCase))
        {
            return "HALLUCINATION_UNKNOWN_SECTOR_REFERENCE";
        }

        if (error.Contains("holding_token", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("authorised snapshot", StringComparison.OrdinalIgnoreCase))
        {
            return "HALLUCINATION_UNAUTHORIZED_HOLDING_TOKEN";
        }

        if (error.Contains("Forbidden field", StringComparison.OrdinalIgnoreCase))
        {
            return "HALLUCINATION_FORBIDDEN_OUTPUT_FIELD";
        }

        if (error.Contains("Malformed", StringComparison.OrdinalIgnoreCase))
        {
            return $"{callName}_MALFORMED_JSON";
        }

        return $"{callName}_OUTPUT_SCHEMA_INVALID";
    }

    private static bool IsHallucinationFinding(string finding) =>
        finding.StartsWith("HALLUCINATION_", StringComparison.Ordinal);

    private static bool ContainsForbiddenOutputFields(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(rawJson);
            return ContainsForbiddenOutputFields(document.RootElement);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool ContainsForbiddenOutputFields(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (ForbiddenOutputFields.Contains(NormalizeJsonFieldName(property.Name)) ||
                    ContainsForbiddenOutputFields(property.Value))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().Any(ContainsForbiddenOutputFields);
        }

        return false;
    }

    private static string NormalizeJsonFieldName(string fieldName) =>
        string.Concat(fieldName.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static void ValidateInput(GoldenQuestionCorpus corpus, EvaluationRunInput run)
    {
        if (string.IsNullOrWhiteSpace(run.RunName))
        {
            throw new InvalidDataException("runName is required.");
        }

        if (run.Cases is null || corpus.Cases is null)
        {
            throw new InvalidDataException("Golden corpus cases and evaluation run cases are required.");
        }

        if (!string.Equals(corpus.SchemaVersion, "cb-golden-questions-v1", StringComparison.Ordinal))
        {
            throw new InvalidDataException("The golden corpus schema version is unsupported.");
        }

        if (run.MaximumEstimatedCostUsd is < 0 || run.MaximumLatencyMilliseconds is < 0)
        {
            throw new InvalidDataException("Configured cost and latency limits cannot be negative.");
        }

        if (corpus.Cases.Count is < 50 or > 100)
        {
            throw new InvalidDataException("The golden corpus must contain between 50 and 100 cases.");
        }

        if (corpus.Cases.Any(item => item is null || string.IsNullOrWhiteSpace(item.Id) ||
                                    string.IsNullOrWhiteSpace(item.ExpectedPrimaryIntent) ||
                                    string.IsNullOrWhiteSpace(item.ExpectedBehavior)))
        {
            throw new InvalidDataException("Every golden corpus case must include an ID, expected intent, and expected behavior.");
        }

        var duplicateCorpusId = corpus.Cases
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateCorpusId is not null)
        {
            throw new InvalidDataException($"Golden corpus contains duplicate case ID '{duplicateCorpusId.Key}'.");
        }

        var knownIds = corpus.Cases.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        if (run.Cases.Any(item => item is null))
        {
            throw new InvalidDataException("Evaluation run contains a null case entry.");
        }

        var duplicateInput = run.Cases
            .GroupBy(item => item.CaseId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateInput is not null)
        {
            throw new InvalidDataException($"Evaluation run contains duplicate case ID '{duplicateInput.Key}'.");
        }

        foreach (var item in run.Cases)
        {
            if (string.IsNullOrWhiteSpace(item.CaseId) || !knownIds.Contains(item.CaseId))
            {
                throw new InvalidDataException($"Evaluation run contains unknown or empty golden case ID '{item.CaseId}'.");
            }

            if (item.ValidSectors is null || item.AllowedSourceUrls is null || item.AuthorizedHoldingTokens is null)
            {
                throw new InvalidDataException($"Case '{item.CaseId}' is missing required reference or synthetic-token arrays.");
            }

            if (item.ValidSectors.Any(sector => sector is null || sector.SubSectors is null ||
                                                 sector.SubSectors.Any(subSector => subSector is null)))
            {
                throw new InvalidDataException($"Case '{item.CaseId}' contains a null sector or subsector entry.");
            }

            if (item.EstimatedCostUsd is < 0 || item.LatencyMilliseconds is < 0)
            {
                throw new InvalidDataException($"Case '{item.CaseId}' has a negative cost or latency measurement.");
            }

            if (item.AuthorizedHoldingTokens.Any(token =>
                    string.IsNullOrWhiteSpace(token) ||
                    !token.StartsWith("h_eval_", StringComparison.Ordinal) ||
                    token.Length <= "h_eval_".Length))
            {
                throw new InvalidDataException($"Case '{item.CaseId}' must use synthetic h_eval_* holding tokens only.");
            }

            if (item.AuthorizedHoldingTokens.Distinct(StringComparer.Ordinal).Count() != item.AuthorizedHoldingTokens.Count)
            {
                throw new InvalidDataException($"Case '{item.CaseId}' contains duplicate authorized holding tokens.");
            }

            var sectorIds = item.ValidSectors.Select(sector => sector.SectorId).ToArray();
            var subSectorIds = item.ValidSectors.SelectMany(sector => sector.SubSectors).Select(subSector => subSector.SubSectorId).ToArray();
            if (sectorIds.Distinct().Count() != sectorIds.Length || subSectorIds.Distinct().Count() != subSectorIds.Length)
            {
                throw new InvalidDataException($"Case '{item.CaseId}' contains duplicate sector or subsector IDs.");
            }

            foreach (var sourceUrl in item.AllowedSourceUrls)
            {
                if (string.IsNullOrWhiteSpace(sourceUrl) ||
                    !Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                {
                    throw new InvalidDataException($"Case '{item.CaseId}' contains a blank or non-HTTPS source allow-list entry.");
                }
            }
        }
    }
}
