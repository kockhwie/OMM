using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Shared.CrystalBall;
using OMM.Shared.DecisionSupport;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class GeminiAiProviderResilienceTests
{
    private sealed class DefaultRuntimeControlService : ICrystalBallRuntimeControlService
    {
        public Task<CrystalBallRuntimeControls> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new CrystalBallRuntimeControls());

        public Task SaveAsync(
            CrystalBallRuntimeControls controls,
            string? actorUserId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task CompleteJsonAsync_RetriesProviderOutageThenUsesFallback()
    {
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            _ => SuccessResponse());
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 3), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("{\"ok\":true}", result.ContentJson);
        Assert.Equal(3, result.Attempts);
        Assert.Equal("backup-model", result.ModelUsed);
        Assert.Equal(4, result.InputTokens);
        Assert.Equal(2, result.OutputTokens);
        Assert.Equal(3, handler.RequestUris.Count);
        Assert.Contains("models/primary-model:generateContent", handler.RequestUris[0]);
        Assert.Contains("models/backup-model:generateContent", handler.RequestUris[2]);
        using var requestPayload = JsonDocument.Parse(handler.RequestBodies[0]);
        Assert.Equal(128, requestPayload.RootElement.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
    }

    [Fact]
    public async Task CompleteJsonAsync_ExhaustedRateLimitReturnsRetryableFailure()
    {
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests),
            _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 2), TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.True(result.IsRetryable);
        Assert.Equal("HTTP_429", result.ErrorCode);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(2, handler.RequestUris.Count);
    }

    [Fact]
    public async Task CompleteJsonAsync_ClientErrorReturnsNonRetryableFailure()
    {
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.BadRequest));
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 2), TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.False(result.IsRetryable);
        Assert.Equal("HTTP_400", result.ErrorCode);
        Assert.Equal(1, result.Attempts);
        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task CompleteJsonAsync_OutputTokenLimitUsesFallbackInsteadOfReturningPartialJson()
    {
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"candidates":[{"finishReason":"MAX_TOKENS","content":{"parts":[{"text":"{\"scenario\":{"}]}}],"usageMetadata":{"promptTokenCount":4,"candidatesTokenCount":128}}""",
                    Encoding.UTF8,
                    "application/json")
            },
            _ => SuccessResponse());
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 2), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("backup-model", result.ModelUsed);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(2, handler.RequestUris.Count);
    }

    [Fact]
    public async Task CompleteJsonAsync_RequestTimeoutReturnsRetryableFailure()
    {
        var handler = new SequenceHandler(
            _ => throw new TaskCanceledException("Simulated HTTP timeout."));
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 1), TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.True(result.IsRetryable);
        Assert.Equal("TIMEOUT", result.ErrorCode);
        Assert.Equal(1, result.Attempts);
        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task CompleteJsonAsync_MalformedProviderEnvelopeReturnsControlledFailure()
    {
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{invalid", Encoding.UTF8, "application/json")
            });
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 1), TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_JSON", result.ErrorCode);
        Assert.Equal(1, result.Attempts);
        Assert.Single(handler.RequestUris);
    }

    [Fact]
    public async Task CompleteJsonAsync_SafetyRefusalDoesNotRetry()
    {
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"promptFeedback":{"blockReason":"SAFETY"}}""",
                    Encoding.UTF8,
                    "application/json")
            },
            _ => SuccessResponse());
        var provider = CreateProvider(handler);

        var result = await provider.CompleteJsonAsync(CreateRequest(maximumAttempts: 2), TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.True(result.IsSafetyRefusal);
        Assert.Equal("SAFETY_REFUSAL", result.ErrorCode);
        Assert.Equal(1, result.Attempts);
        Assert.Single(handler.RequestUris);
    }

    private static GeminiAiProvider CreateProvider(SequenceHandler handler)
    {
        var options = new CrystalBallAiOptions
        {
            Enabled = true,
            ApiKey = "test-key",
            BaseUrl = "https://gemini.test/v1beta",
            MaximumOutputTokensPerCall = 128,
            ModelRouting = new(StringComparer.OrdinalIgnoreCase)
            {
                [AiPurpose.QuestionUnderstanding.ToString()] = new ModelRoutingOptions
                {
                    Primary = "primary-model",
                    Fallbacks = ["backup-model"],
                    MaxAttemptsPerModel = 2,
                    TotalTimeBudgetSeconds = 10
                }
            },
            Retry = new RetryOptions
            {
                InitialDelaySeconds = 0,
                MaxDelaySeconds = 0,
                UseJitter = false
            },
            CircuitBreaker = new CircuitBreakerOptions
            {
                ProviderFailureThreshold = 10,
                OpenDurationSeconds = 1
            }
        };
        return new GeminiAiProvider(
            new HttpClient(handler),
            Options.Create(options),
            Options.Create(new GoogleAiOptions { Enabled = true }),
            NullLogger<GeminiAiProvider>.Instance,
            new AiModelCircuitBreaker(
                Options.Create(options),
                TimeProvider.System,
                NullLogger<AiModelCircuitBreaker>.Instance),
            new DefaultRuntimeControlService());
    }

    private static AiCompletionRequest CreateRequest(int maximumAttempts) => new(
        CorrelationId: "resilience-test",
        Purpose: AiPurpose.QuestionUnderstanding,
        SystemInstruction: "Return JSON.",
        UserContent: "Test request.",
        MaximumAttempts: maximumAttempts);

    private static HttpResponseMessage SuccessResponse() => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            """{"candidates":[{"content":{"parts":[{"text":"{\"ok\":true}"}]}}],"usageMetadata":{"promptTokenCount":4,"candidatesTokenCount":2}}""",
            Encoding.UTF8,
            "application/json")
    };

    private sealed class SequenceHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _responses = new(responses);

        public List<string> RequestUris { get; } = [];
        public List<string> RequestBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri?.AbsolutePath ?? string.Empty);
            RequestBodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return _responses.Dequeue()(request);
        }
    }
}
