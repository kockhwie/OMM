using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace OMM.Shared.CrystalBall;

public static class CrystalBallDiagnostics
{
    public const string InstrumentationName = "OMM.CrystalBall";

    public static ActivitySource ActivitySource { get; } = new(InstrumentationName, "2.6.0");

    private static readonly Meter Meter = new(InstrumentationName, "2.6.0");
    private static readonly Counter<long> AnalysisStarted = Meter.CreateCounter<long>(
        "crystalball.analyses.started", "{analysis}", "Crystal Ball analysis submissions started.");
    private static readonly Counter<long> AnalysisFinished = Meter.CreateCounter<long>(
        "crystalball.analyses.finished", "{analysis}", "Crystal Ball analysis submissions by outcome.");
    private static readonly Histogram<double> AnalysisDuration = Meter.CreateHistogram<double>(
        "crystalball.analysis.duration", "s", "Elapsed time for a Crystal Ball analysis submission.");
    private static readonly Counter<long> AiCompletions = Meter.CreateCounter<long>(
        "crystalball.ai.completions", "{completion}", "AI completions by provider, purpose, and outcome.");
    private static readonly Counter<long> AiAttempts = Meter.CreateCounter<long>(
        "crystalball.ai.attempts", "{attempt}", "Provider retry and fallback attempts reported for completions.");
    private static readonly Histogram<double> AiCompletionDuration = Meter.CreateHistogram<double>(
        "crystalball.ai.completion.duration", "s", "Elapsed time for AI completion including provider retries.");
    private static readonly Counter<long> AiInputTokens = Meter.CreateCounter<long>(
        "crystalball.ai.input_tokens", "{token}", "AI input tokens reported by the provider.");
    private static readonly Counter<long> AiOutputTokens = Meter.CreateCounter<long>(
        "crystalball.ai.output_tokens", "{token}", "AI output tokens reported by the provider.");
    private static readonly Counter<double> AiEstimatedCost = Meter.CreateCounter<double>(
        "crystalball.ai.estimated_cost", "USD", "Estimated AI provider cost in USD.");

    public static void RecordAnalysisStarted() => AnalysisStarted.Add(1);

    public static void RecordAnalysisFinished(string outcome, TimeSpan duration)
    {
        var tags = new TagList { { "outcome", outcome } };
        AnalysisFinished.Add(1, tags);
        AnalysisDuration.Record(duration.TotalSeconds, tags);
    }

    public static void RecordAiCompletion(
        string provider,
        string purpose,
        AiCompletionResult result,
        TimeSpan duration)
    {
        var outcome = result.Succeeded ? "succeeded" : "failed";
        var tags = new TagList
        {
            { "provider", provider },
            { "purpose", purpose },
            { "outcome", outcome }
        };
        if (!string.IsNullOrWhiteSpace(result.ModelUsed))
        {
            tags.Add("model", result.ModelUsed);
        }

        AiCompletions.Add(1, tags);
        AiAttempts.Add(result.Attempts, tags);
        AiCompletionDuration.Record(duration.TotalSeconds, tags);
        if (result.InputTokens > 0)
        {
            AiInputTokens.Add(result.InputTokens, tags);
        }

        if (result.OutputTokens > 0)
        {
            AiOutputTokens.Add(result.OutputTokens, tags);
        }

        if (result.EstimatedCostUsd > 0)
        {
            AiEstimatedCost.Add((double)result.EstimatedCostUsd, tags);
        }
    }
}
