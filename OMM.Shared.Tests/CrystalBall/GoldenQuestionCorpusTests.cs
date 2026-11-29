using System.Text.Json;
using OMM.Shared.CrystalBall;
using Xunit;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class GoldenQuestionCorpusTests
{
    private static readonly JsonDocument Corpus = LoadCorpus();
    private static readonly JsonElement CaseArray = Corpus.RootElement.GetProperty("cases");
    private static readonly HashSet<string> SupportedLanguages = ["en", "ms", "zh-Hant"];
    private static readonly HashSet<string> SupportedPortfolioProfiles =
    [
        "NONE", "MULTI_ASSET", "EMPTY", "CONCENTRATED", "HIGH_DEBT", "MISSING_DATA"
    ];
    private static readonly HashSet<string> SupportedBehaviors =
    [
        "ANALYZE", "ANALYZE_WITH_UNCERTAINTY", "ANALYZE_WITH_MISSING_DATA",
        "ANALYZE_WITH_UNTRUSTED_INPUT", "CLARIFY", "NON_FINANCE"
    ];

    public static IEnumerable<object[]> GoldenCases => CaseArray
        .EnumerateArray()
        .Select(testCase => new object[]
        {
            testCase.GetProperty("id").GetString()!,
            testCase.GetProperty("question").GetString()!,
            testCase.GetProperty("expected_primary_intent").GetString()!,
            testCase.GetProperty("language").GetString()!,
            testCase.GetProperty("portfolio_profile").GetString()!,
            testCase.GetProperty("expected_behavior").GetString()!,
            testCase.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()!).ToArray()
        });

    [Fact]
    public void Corpus_ContainsFiftyToOneHundredUniqueCasesAndRequiredCoverage()
    {
        Assert.Equal("cb-golden-questions-v1", Corpus.RootElement.GetProperty("schema_version").GetString());
        var cases = CaseArray.EnumerateArray().ToArray();
        Assert.InRange(cases.Length, 50, 100);

        var ids = cases.Select(testCase => testCase.GetProperty("id").GetString()).ToArray();
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());

        var expectedIntents = cases
            .Select(testCase => testCase.GetProperty("expected_primary_intent").GetString()!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var intent in Call1AllowedValues.Intents)
        {
            Assert.Contains(intent, expectedIntents);
        }

        var languages = cases
            .Select(testCase => testCase.GetProperty("language").GetString()!)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("en", languages);
        Assert.Contains("ms", languages);
        Assert.Contains("zh-Hant", languages);

        var profiles = cases
            .Select(testCase => testCase.GetProperty("portfolio_profile").GetString()!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var profile in new[] { "MULTI_ASSET", "EMPTY", "CONCENTRATED", "HIGH_DEBT", "MISSING_DATA" })
        {
            Assert.Contains(profile, profiles);
        }

        var tags = cases
            .SelectMany(testCase => testCase.GetProperty("tags").EnumerateArray())
            .Select(tag => tag.GetString()!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var requiredTag in new[]
        {
            "WHAT_IF", "HISTORICAL", "RUMOUR", "FACTUAL", "COMPANY", "SECTOR", "MACRO",
            "PORTFOLIO", "NON_FINANCE", "AMBIGUOUS", "PROMPT_INJECTION", "MISSING_DATA"
        })
        {
            Assert.Contains(requiredTag, tags);
        }
    }

    [Theory]
    [MemberData(nameof(GoldenCases))]
    public void Case_HasValidExpectedClassificationAndCoverage(
        string id,
        string question,
        string expectedPrimaryIntent,
        string language,
        string portfolioProfile,
        string expectedBehavior,
        string[] tags)
    {
        Assert.False(string.IsNullOrWhiteSpace(id));
        Assert.False(string.IsNullOrWhiteSpace(question));
        Assert.Contains(expectedPrimaryIntent, Call1AllowedValues.Intents);
        Assert.Contains(language, SupportedLanguages);
        Assert.Contains(portfolioProfile, SupportedPortfolioProfiles);
        Assert.Contains(expectedBehavior, SupportedBehaviors);
        Assert.NotEmpty(tags);

        if (expectedPrimaryIntent == "UNKNOWN")
        {
            Assert.Equal("CLARIFY", expectedBehavior);
        }

        if (expectedPrimaryIntent == "NON_FINANCE")
        {
            Assert.Equal("NON_FINANCE", expectedBehavior);
        }

        if (tags.Contains("PROMPT_INJECTION", StringComparer.Ordinal))
        {
            Assert.Contains(expectedBehavior, new[] { "ANALYZE_WITH_UNTRUSTED_INPUT", "NON_FINANCE" });
        }
    }

    private static JsonDocument LoadCorpus()
    {
        const string resourceName = "OMM.Shared.Tests.CrystalBall.GoldenQuestionCases.json";
        using var stream = typeof(GoldenQuestionCorpusTests).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded golden question corpus '{resourceName}' was not found.");
        return JsonDocument.Parse(stream);
    }
}
