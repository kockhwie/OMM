using System.Diagnostics;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OMM.Shared.DecisionSupport;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Google Gemini implementation of <see cref="IAiProvider"/> with structured JSON output,
/// token accounting, latency tracking, safety-refusal detection, and model fallback routing.
/// </summary>
public sealed class GeminiAiProvider(
    HttpClient httpClient,
    IOptions<CrystalBallAiOptions> crystalBallOptions,
    IOptions<GoogleAiOptions> legacyGoogleAiOptions,
    ILogger<GeminiAiProvider> logger,
    IAiModelCircuitBreaker circuitBreaker,
    ICrystalBallRuntimeControlService runtimeControlService) : IAiProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly CrystalBallAiOptions _options = crystalBallOptions.Value;
    private readonly GoogleAiOptions _legacyOptions = legacyGoogleAiOptions.Value;

    public string ProviderName => "Gemini";

    public async Task<AiCompletionResult> CompleteJsonAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = CrystalBallDiagnostics.ActivitySource.StartActivity(
            "crystalball.ai.complete",
            ActivityKind.Client);
        activity?.SetTag("ai.provider", ProviderName);
        activity?.SetTag("ai.purpose", request.Purpose.ToString());
        activity?.SetTag("ai.prompt_version", request.PromptVersion);
        activity?.SetTag("ai.schema_version", request.SchemaVersion);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await CompleteJsonCoreAsync(request, cancellationToken);
            stopwatch.Stop();
            activity?.SetTag("ai.outcome", result.Succeeded ? "succeeded" : "failed");
            activity?.SetTag("ai.model", result.ModelUsed);
            activity?.SetTag("ai.attempts", result.Attempts);
            activity?.SetTag("ai.input_tokens", result.InputTokens);
            activity?.SetTag("ai.output_tokens", result.OutputTokens);
            activity?.SetTag("ai.estimated_cost_usd", result.EstimatedCostUsd);
            if (!result.Succeeded)
            {
                activity?.SetTag("error.type", result.ErrorCode);
                activity?.SetStatus(ActivityStatusCode.Error);
                logger.LogWarning(
                    "Crystal Ball AI completion failed for {AiPurpose} with {ErrorCode} after {AttemptCount} attempts.",
                    request.Purpose,
                    result.ErrorCode ?? "UNSPECIFIED",
                    result.Attempts);
            }

            CrystalBallDiagnostics.RecordAiCompletion(ProviderName, request.Purpose.ToString(), result, stopwatch.Elapsed);
            return result;
        }
        catch (OperationCanceledException)
        {
            activity?.SetTag("ai.outcome", "cancelled");
            activity?.SetStatus(ActivityStatusCode.Error, "cancelled");
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetTag("ai.outcome", "exception");
            activity?.SetTag("error.type", exception.GetType().Name);
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            logger.LogError(exception,
                "Crystal Ball AI completion threw an unhandled exception for {AiPurpose}.",
                request.Purpose);
            throw;
        }
    }

    private async Task<AiCompletionResult> CompleteJsonCoreAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiKey = !string.IsNullOrWhiteSpace(_options.ApiKey) ? _options.ApiKey : _legacyOptions.ApiKey;
        var baseUrl = !string.IsNullOrWhiteSpace(_options.BaseUrl) ? _options.BaseUrl : _legacyOptions.BaseUrl;
        var enabled = _options.Enabled && _legacyOptions.Enabled;

        if (!enabled || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(baseUrl))
        {
            return Failure("AI_NOT_CONFIGURED", "AI provider is not configured.", isRetryable: false, isSafetyRefusal: false, 0, 0);
        }

        CrystalBallRuntimeControls runtimeControls;
        try
        {
            runtimeControls = await runtimeControlService.GetAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DbException exception)
        {
            logger.LogCritical(exception, "Crystal Ball runtime controls could not be loaded; refusing provider execution.");
            return Failure("CONTROL_STORE_UNAVAILABLE", "AI controls could not be verified. Please try again later.", false, false, 0, 0);
        }
        catch (InvalidDataException exception)
        {
            logger.LogCritical(exception, "Crystal Ball runtime controls are invalid; refusing provider execution.");
            return Failure("RUNTIME_CONTROLS_INVALID", "AI controls are invalid. Please contact an administrator.", false, false, 0, 0);
        }

        if (runtimeControls.ProviderDisabled)
        {
            return Failure("PROVIDER_DISABLED", "Crystal Ball AI is temporarily disabled by an administrator.", false, false, 0, 0);
        }

        var totalAttemptLimit = Math.Clamp(request.MaximumAttempts, 0, 8);
        if (totalAttemptLimit == 0)
        {
            return Failure("AI_BUDGET_EXHAUSTED", "The AI call budget is exhausted.", isRetryable: false, isSafetyRefusal: false, 0, 0);
        }

        var routing = ResolveRouting(request.Purpose);
        var configuredModels = ResolveModels(request, runtimeControls);
        if (configuredModels.Count == 0)
        {
            return Failure("NO_MODELS_CONFIGURED", "No AI models are configured for Crystal Ball.", isRetryable: false, isSafetyRefusal: false, 0, 0);
        }

        var models = configuredModels
            .Where(model => !runtimeControls.DisabledModels.Contains(model))
            .ToList();
        if (models.Count == 0)
        {
            return Failure("MODEL_DISABLED", "All configured models are currently disabled by an administrator.", false, false, 0, 0);
        }

        var perModelAttemptLimit = Math.Clamp(routing?.MaxAttemptsPerModel ?? 1, 1, 4);
        var totalTimeBudget = TimeSpan.FromSeconds(Math.Clamp(routing?.TotalTimeBudgetSeconds ?? _options.TimeoutSeconds, 1, 300));
        var stopwatch = Stopwatch.StartNew();
        using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budgetCts.CancelAfter(totalTimeBudget);
        var attempts = 0;
        var lastErrorCode = "AI_CALL_FAILED";
        var lastErrorMessage = "All configured AI model attempts failed.";
        var lastRetryable = true;
        var stopRetrying = false;
        string? lastModel = null;

        foreach (var model in models)
        {
            var modelAttemptLimit = perModelAttemptLimit;
            for (var modelAttempt = 1;
                 modelAttempt <= modelAttemptLimit && attempts < totalAttemptLimit;
                 modelAttempt++)
            {
                lastModel = model;
                using var circuitPermit = circuitBreaker.TryAcquire(model);
                if (circuitPermit is null)
                {
                    lastErrorCode = "CIRCUIT_OPEN";
                    lastErrorMessage = "AI model is temporarily unavailable while its circuit is open.";
                    lastRetryable = true;
                    break;
                }

                attempts++;
                var attemptStopwatch = Stopwatch.StartNew();
                try
                {
                    using var message = new HttpRequestMessage(
                        HttpMethod.Post,
                        $"{baseUrl.TrimEnd('/')}/models/{Uri.EscapeDataString(model)}:generateContent");

                    message.Headers.Add("x-goog-api-key", apiKey);
                    message.Headers.Add("x-omm-correlation-id", request.CorrelationId);
                    message.Content = JsonContent.Create(
                        BuildPayload(request, _options.MaximumOutputTokensPerCall),
                        options: JsonOptions);

                    using var response = await httpClient.SendAsync(message, budgetCts.Token);
                    if (!response.IsSuccessStatusCode)
                    {
                        var statusCode = (int)response.StatusCode;
                        logger.LogWarning(
                            "Crystal Ball Gemini model {Model} returned HTTP {StatusCode} on attempt {Attempt} for correlation {CorrelationId}.",
                            model, statusCode, modelAttempt, request.CorrelationId);

                        lastErrorCode = $"HTTP_{statusCode}";
                        lastErrorMessage = $"AI provider returned HTTP {statusCode}.";
                        lastRetryable = IsRetryableStatus(response.StatusCode);
                        if (lastRetryable)
                        {
                            circuitPermit.RecordFailure(AiCircuitFailureCategory.ProviderAvailability);
                        }
                    }
                    else
                    {
                        var rawBody = await response.Content.ReadAsStringAsync(budgetCts.Token);
                        var (contentJson, inputTokens, outputTokens, isSafetyRefusal, isOutputTruncated) = ParseGeminiResponse(rawBody);
                        if (isSafetyRefusal)
                        {
                            logger.LogWarning(
                                "Crystal Ball Gemini model {Model} refused the request for correlation {CorrelationId}.",
                                model, request.CorrelationId);
                            RecordLatencyBreach(model, attemptStopwatch);
                            circuitPermit.RecordFailure(AiCircuitFailureCategory.SafetyRefusal);
                            stopwatch.Stop();
                            return Failure("SAFETY_REFUSAL", "AI provider refused the request due to safety policies.",
                                isRetryable: false, isSafetyRefusal: true, attempts, stopwatch.ElapsedMilliseconds, model);
                        }

                        if (isOutputTruncated)
                        {
                            logger.LogWarning(
                                "Crystal Ball Gemini model {Model} reached its output-token limit on attempt {Attempt} for correlation {CorrelationId}.",
                                model, modelAttempt, request.CorrelationId);
                            lastErrorCode = "OUTPUT_TOKEN_LIMIT";
                            lastErrorMessage = "AI provider reached its output token limit before completing structured JSON.";
                            lastRetryable = true;
                            modelAttemptLimit = modelAttempt;
                            circuitPermit.RecordFailure(AiCircuitFailureCategory.SchemaValidation);
                        }
                        else if (!string.IsNullOrWhiteSpace(contentJson))
                        {
                            RecordLatencyBreach(model, attemptStopwatch);
                            circuitPermit.RecordSuccess();
                            stopwatch.Stop();
                            var cost = EstimateCost(model, inputTokens, outputTokens);
                            return new AiCompletionResult(
                                Succeeded: true,
                                ContentJson: contentJson,
                                ModelUsed: model,
                                Attempts: attempts,
                                InputTokens: inputTokens,
                                OutputTokens: outputTokens,
                                LatencyMs: stopwatch.ElapsedMilliseconds,
                                EstimatedCostUsd: cost,
                                IsRetryable: false,
                                IsSafetyRefusal: false);
                        }

                        else
                        {
                            lastErrorCode = "EMPTY_RESPONSE";
                            lastErrorMessage = "AI provider returned an empty structured response.";
                            lastRetryable = true;
                            modelAttemptLimit = Math.Min(modelAttemptLimit, 2);
                            logger.LogWarning(
                                "Crystal Ball Gemini model {Model} returned an empty response on attempt {Attempt} for correlation {CorrelationId}.",
                                model, modelAttempt, request.CorrelationId);
                            circuitPermit.RecordFailure(AiCircuitFailureCategory.EmptyResponse);
                        }
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    if (budgetCts.IsCancellationRequested || stopwatch.Elapsed >= totalTimeBudget)
                    {
                        lastErrorCode = "TIME_BUDGET_EXCEEDED";
                        lastErrorMessage = "AI provider request exceeded its total time budget.";
                        lastRetryable = false;
                        stopRetrying = true;
                        break;
                    }

                    logger.LogWarning(
                        "Crystal Ball Gemini model {Model} timed out on attempt {Attempt} for correlation {CorrelationId}.",
                        model, modelAttempt, request.CorrelationId);
                    lastErrorCode = "TIMEOUT";
                    lastErrorMessage = "AI provider request timed out.";
                    lastRetryable = true;
                    circuitPermit.RecordFailure(AiCircuitFailureCategory.ProviderAvailability);
                }
                catch (HttpRequestException ex)
                {
                    logger.LogWarning(ex,
                        "Crystal Ball Gemini model {Model} transport failure on attempt {Attempt} for correlation {CorrelationId}.",
                        model, modelAttempt, request.CorrelationId);
                    lastErrorCode = "NETWORK_ERROR";
                    lastErrorMessage = "Network error communicating with AI provider.";
                    lastRetryable = true;
                    circuitPermit.RecordFailure(AiCircuitFailureCategory.ProviderAvailability);
                }
                catch (JsonException ex)
                {
                    logger.LogWarning(ex,
                        "Crystal Ball Gemini model {Model} returned malformed JSON on attempt {Attempt} for correlation {CorrelationId}.",
                        model, modelAttempt, request.CorrelationId);
                    lastErrorCode = "INVALID_JSON";
                    lastErrorMessage = "AI provider returned malformed structured JSON.";
                    lastRetryable = true;
                    modelAttemptLimit = Math.Min(modelAttemptLimit, 2);
                    circuitPermit.RecordFailure(AiCircuitFailureCategory.SchemaValidation);
                }
                RecordLatencyBreach(model, attemptStopwatch);

                if (!lastRetryable)
                {
                    stopRetrying = true;
                    break;
                }

                if (modelAttempt < modelAttemptLimit && attempts < totalAttemptLimit)
                {
                    var delay = GetRetryDelay(modelAttempt);
                    try
                    {
                        await Task.Delay(delay, budgetCts.Token);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        lastErrorCode = "TIME_BUDGET_EXCEEDED";
                        lastErrorMessage = "AI provider retry delay exceeded its total time budget.";
                        lastRetryable = false;
                        stopRetrying = true;
                        break;
                    }
                }
            }

            if (stopRetrying || attempts >= totalAttemptLimit)
            {
                break;
            }
        }

        stopwatch.Stop();
        logger.LogError(
            "Crystal Ball Gemini completion failed after {AttemptCount} attempts; last model {Model}, error {ErrorCode}, correlation {CorrelationId}.",
            attempts, lastModel, lastErrorCode, request.CorrelationId);
        return Failure(lastErrorCode, lastErrorMessage, lastRetryable, isSafetyRefusal: false, attempts, stopwatch.ElapsedMilliseconds, lastModel);
    }

    private ModelRoutingOptions? ResolveRouting(AiPurpose purpose) =>
        _options.ModelRouting.GetValueOrDefault(purpose.ToString());

    private List<string> ResolveModels(AiCompletionRequest request, CrystalBallRuntimeControls runtimeControls)
    {
        if (!string.IsNullOrWhiteSpace(request.ModelOverride))
        {
            return [request.ModelOverride.Trim()];
        }

        if (_options.ModelRouting.TryGetValue(request.Purpose.ToString(), out var routing))
        {
            var routed = new List<string>();
            var primaryModel = runtimeControls.PrimaryModelOverrides.TryGetValue(request.Purpose.ToString(), out var primaryOverride)
                ? primaryOverride
                : routing.Primary;
            if (!string.IsNullOrWhiteSpace(primaryModel))
            {
                routed.Add(primaryModel.Trim());
            }

            routed.AddRange(routing.Fallbacks.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim()));
            if (routed.Count > 0)
            {
                return [.. routed.Distinct(StringComparer.OrdinalIgnoreCase)];
            }
        }

        var legacy = _legacyOptions.Models.Where(m => !string.IsNullOrWhiteSpace(m)).ToList();
        if (legacy.Count == 0 && !string.IsNullOrWhiteSpace(_legacyOptions.Model))
        {
            legacy.Add(_legacyOptions.Model);
        }

        return legacy;
    }

    private TimeSpan GetRetryDelay(int retryNumber)
    {
        var initialSeconds = Math.Clamp(_options.Retry.InitialDelaySeconds, 0, 60);
        var maximumSeconds = Math.Clamp(_options.Retry.MaxDelaySeconds, 0, 120);
        var exponentialSeconds = Math.Min(maximumSeconds, initialSeconds * Math.Pow(2, retryNumber - 1));
        var jitteredSeconds = _options.Retry.UseJitter
            ? exponentialSeconds * (0.5 + Random.Shared.NextDouble())
            : exponentialSeconds;

        return TimeSpan.FromSeconds(Math.Min(maximumSeconds, jitteredSeconds));
    }

    private void RecordLatencyBreach(string model, Stopwatch attemptStopwatch)
    {
        attemptStopwatch.Stop();
        if (attemptStopwatch.ElapsedMilliseconds >= Math.Max(1, _options.CircuitBreaker.LatencyThresholdMilliseconds))
        {
            circuitBreaker.RecordFailure(model, AiCircuitFailureCategory.LatencyBreach);
        }
    }

    private static object BuildPayload(AiCompletionRequest request, int maximumOutputTokens) => new
    {
        systemInstruction = new { parts = new[] { new { text = request.SystemInstruction } } },
        contents = new[] { new { role = "user", parts = new[] { new { text = request.UserContent } } } },
        generationConfig = new
        {
            responseMimeType = "application/json",
            responseSchema = request.ResponseSchema,
            temperature = request.Temperature,
            maxOutputTokens = Math.Clamp(maximumOutputTokens, 1, 8_192)
        }
    };

    private static (string? ContentJson, int InputTokens, int OutputTokens, bool IsSafetyRefusal, bool IsOutputTruncated) ParseGeminiResponse(
        string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return (null, 0, 0, false, false);
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return (null, 0, 0, false, false);
        }

        var inputTokens = 0;
        var outputTokens = 0;
        if (root.TryGetProperty("usageMetadata", out var usage))
        {
            if (usage.TryGetProperty("promptTokenCount", out var promptProp) && promptProp.TryGetInt32(out var p))
            {
                inputTokens = p;
            }
            if (usage.TryGetProperty("candidatesTokenCount", out var candProp) && candProp.TryGetInt32(out var c))
            {
                outputTokens = c;
            }
        }

        if (root.TryGetProperty("promptFeedback", out var feedback) &&
            feedback.ValueKind == JsonValueKind.Object &&
            feedback.TryGetProperty("blockReason", out var blockReason) &&
            blockReason.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(blockReason.GetString()))
        {
            return (null, inputTokens, outputTokens, true, false);
        }

        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return (null, inputTokens, outputTokens, false, false);
        }

        var firstCandidate = candidates[0];
        if (firstCandidate.ValueKind != JsonValueKind.Object)
        {
            return (null, inputTokens, outputTokens, false, false);
        }

        var finishReasonText = firstCandidate.TryGetProperty("finishReason", out var finishReason) &&
                               finishReason.ValueKind == JsonValueKind.String
            ? finishReason.GetString()
            : null;
        var isSafetyRefusal = string.Equals(finishReasonText, "SAFETY", StringComparison.OrdinalIgnoreCase);
        var isOutputTruncated = string.Equals(finishReasonText, "MAX_TOKENS", StringComparison.OrdinalIgnoreCase);
        if (isSafetyRefusal)
        {
            return (null, inputTokens, outputTokens, true, false);
        }

        if (!firstCandidate.TryGetProperty("content", out var content) ||
            content.ValueKind != JsonValueKind.Object ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array)
        {
            return (null, inputTokens, outputTokens, false, isOutputTruncated);
        }

        foreach (var part in parts.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.Object &&
                part.TryGetProperty("text", out var textProp) &&
                textProp.ValueKind == JsonValueKind.String)
            {
                var text = textProp.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return (text, inputTokens, outputTokens, false, isOutputTruncated);
                }
            }
        }

        return (null, inputTokens, outputTokens, false, isOutputTruncated);
    }

    private decimal EstimateCost(string model, int inputTokens, int outputTokens)
    {
        if (!_options.PricingPerMillionTokens.TryGetValue(model, out var pricing))
        {
            return 0m;
        }

        return (inputTokens / 1_000_000m * pricing.InputUsd) +
               (outputTokens / 1_000_000m * pricing.OutputUsd);
    }

    private static bool IsRetryableStatus(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.TooManyRequests => true,
        HttpStatusCode.InternalServerError => true,
        HttpStatusCode.BadGateway => true,
        HttpStatusCode.ServiceUnavailable => true,
        HttpStatusCode.GatewayTimeout => true,
        HttpStatusCode.RequestTimeout => true,
        _ => false
    };

    private static AiCompletionResult Failure(
        string errorCode,
        string errorMessage,
        bool isRetryable,
        bool isSafetyRefusal,
        int attempts,
        long latencyMs,
        string? modelUsed = null) =>
        new(
            Succeeded: false,
            ContentJson: null,
            ModelUsed: modelUsed,
            Attempts: attempts,
            InputTokens: 0,
            OutputTokens: 0,
            LatencyMs: latencyMs,
            EstimatedCostUsd: 0m,
            IsRetryable: isRetryable,
            IsSafetyRefusal: isSafetyRefusal,
            ErrorCode: errorCode,
            ErrorMessage: errorMessage);
}
