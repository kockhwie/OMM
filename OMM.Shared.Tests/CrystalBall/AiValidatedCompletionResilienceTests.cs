using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Shared.CrystalBall;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class AiValidatedCompletionResilienceTests
{
    [Fact]
    public async Task CompleteAsync_RetriesInvalidOutputOnceAndCombinesUsage()
    {
        var provider = new QueueAiProvider(
            Completion("not-json", inputTokens: 10, outputTokens: 5, cost: 0.01m),
            Completion("valid-json", inputTokens: 20, outputTokens: 8, cost: 0.02m));
        var breaker = CreateCircuitBreaker();

        var completion = await AiValidatedCompletion.CompleteAsync(
            provider,
            breaker,
            CreateRequest(),
            Validate,
            capturePromptTrace: true,
            cancellationToken: CancellationToken.None);

        Assert.NotNull(completion.Output);
        Assert.Equal("valid-json", completion.Output.Value);
        Assert.Empty(completion.ValidationErrors);
        Assert.Equal(2, provider.Requests.Count);
        Assert.Contains("did not pass OMM validation", provider.Requests[1].SystemInstruction);
        Assert.Equal(2, completion.AiResult.PromptTraces.Count);
        Assert.Equal(provider.Requests[0].SystemInstruction, completion.AiResult.PromptTraces[0].SystemInstruction);
        Assert.Equal(provider.Requests[0].UserContent, completion.AiResult.PromptTraces[0].UserContent);
        Assert.Equal(provider.Requests[1].SystemInstruction, completion.AiResult.PromptTraces[1].SystemInstruction);
        Assert.Equal(2, completion.AiResult.Attempts);
        Assert.Equal(30, completion.AiResult.InputTokens);
        Assert.Equal(13, completion.AiResult.OutputTokens);
        Assert.Equal(0.03m, completion.AiResult.EstimatedCostUsd);
    }

    [Fact]
    public async Task CompleteAsync_DoesNotRetryInvalidOutputMoreThanOnce()
    {
        var provider = new QueueAiProvider(
            Completion("invalid-one", inputTokens: 1, outputTokens: 1, cost: 0m),
            Completion("invalid-two", inputTokens: 1, outputTokens: 1, cost: 0m),
            Completion("must-not-be-used", inputTokens: 1, outputTokens: 1, cost: 0m));

        var completion = await AiValidatedCompletion.CompleteAsync(
            provider,
            CreateCircuitBreaker(),
            CreateRequest(),
            Validate,
            CancellationToken.None);

        Assert.Null(completion.Output);
        Assert.NotEmpty(completion.ValidationErrors);
        Assert.Equal(2, provider.Requests.Count);
        Assert.Empty(completion.AiResult.PromptTraces);
    }

    private static AiModelCircuitBreaker CreateCircuitBreaker() => new(
        Options.Create(new CrystalBallAiOptions()),
        TimeProvider.System,
        NullLogger<AiModelCircuitBreaker>.Instance);

    private static AiCompletionRequest CreateRequest() => new(
        CorrelationId: "corrective-retry-test",
        Purpose: AiPurpose.QuestionUnderstanding,
        SystemInstruction: "Return valid JSON.",
        UserContent: "Question.");

    private static (ValidatedOutput? Output, IReadOnlyList<string> Errors) Validate(string? json) =>
        json == "valid-json"
            ? (new ValidatedOutput(json), [])
            : (null, ["The response did not pass validation."]);

    private static AiCompletionResult Completion(string json, int inputTokens, int outputTokens, decimal cost) => new(
        Succeeded: true,
        ContentJson: json,
        ModelUsed: "test-model",
        Attempts: 1,
        InputTokens: inputTokens,
        OutputTokens: outputTokens,
        LatencyMs: 1,
        EstimatedCostUsd: cost,
        IsRetryable: false,
        IsSafetyRefusal: false);

    private sealed record ValidatedOutput(string Value);

    private sealed class QueueAiProvider(params AiCompletionResult[] completions) : IAiProvider
    {
        private readonly Queue<AiCompletionResult> _completions = new(completions);

        public string ProviderName => "Test";
        public List<AiCompletionRequest> Requests { get; } = [];

        public Task<AiCompletionResult> CompleteJsonAsync(
            AiCompletionRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(_completions.Dequeue());
        }
    }
}
