using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OMM.Shared.CrystalBall;

namespace OMM.Shared.DecisionSupport;

public static class DecisionSupportServiceCollectionExtensions
{
    public static IServiceCollection AddSharedDecisionSupport(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<GoogleAiOptions>()
            .Bind(configuration.GetSection("GoogleAi"));

        services.AddOptions<CrystalBallFeatureOptions>()
            .Bind(configuration.GetSection(CrystalBallFeatureOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<CrystalBallAiOptions>()
            .Bind(configuration.GetSection("CrystalBall:Ai"));

        services.AddOptions<CrystalBallQuotaOptions>()
            .Bind(configuration.GetSection("CrystalBall:Quota"));

        services.AddOptions<CrystalBallObservabilityOptions>()
            .Bind(configuration.GetSection("CrystalBall:Observability"))
            .Validate(options => options.FailureRateAlertPercent is >= 0 and <= 100,
                "CrystalBall:Observability:FailureRateAlertPercent must be between zero and one hundred.")
            .Validate(options => options.MinimumProviderAttemptsForFailureRateAlert >= 1,
                "CrystalBall:Observability:MinimumProviderAttemptsForFailureRateAlert must be at least one.")
            .Validate(options => options.DailyEstimatedCostAlertUsd >= 0,
                "CrystalBall:Observability:DailyEstimatedCostAlertUsd cannot be negative.")
            .ValidateOnStart();

        AddCrystalBallOtlpExporter(services, configuration);

        services.AddMemoryCache();
        services.AddSingleton<ICrystalBallCache, InMemoryCrystalBallCache>();
        services.AddSingleton<ICrystalBallRuntimeControlService, CrystalBallRuntimeControlService>();
        services.AddSingleton<IAiModelCircuitBreaker, AiModelCircuitBreaker>();

        services.AddHttpClient<IAiProvider, GeminiAiProvider>((serviceProvider, client) =>
        {
            var cbOptions = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<CrystalBallAiOptions>>().Value;
            var legacyOptions = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<GoogleAiOptions>>().Value;
            var timeoutSeconds = cbOptions.TimeoutSeconds > 0 ? cbOptions.TimeoutSeconds : legacyOptions.TimeoutSeconds;
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 120));
        });

        services.AddScoped<IQuestionUnderstandingService, QuestionUnderstandingService>();
        services.AddScoped<IScenarioAnalysisService, ScenarioAnalysisService>();
        services.AddScoped<IPortfolioPlaybookService, PortfolioPlaybookService>();
        services.AddScoped<IMasterDataResolutionService, MasterDataResolutionService>();

        services.AddHttpClient<IInquiryIntentInterpreter, GoogleAiIntentInterpreter>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<GoogleAiOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 60));
        });

        services.AddSingleton<IDeterministicDecisionEngine, DeterministicDecisionEngine>();
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDecisionPathwayStore)))
        {
            services.AddScoped<IDecisionPathwayService, DecisionPathwayService>();
        }

        return services;
    }

    private static void AddCrystalBallOtlpExporter(IServiceCollection services, IConfiguration configuration)
    {
        var endpointValue = configuration["OpenTelemetry:Otlp:Endpoint"] ?? configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        if (string.IsNullOrWhiteSpace(endpointValue))
        {
            return;
        }

        if (!Uri.TryCreate(endpointValue, UriKind.Absolute, out var endpoint))
        {
            throw new InvalidOperationException("OpenTelemetry OTLP endpoint must be an absolute URI.");
        }

        var serviceName = configuration["OpenTelemetry:ServiceName"] ?? configuration["OTEL_SERVICE_NAME"] ?? "OMM";
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics => metrics
                .AddMeter(CrystalBallDiagnostics.InstrumentationName)
                .AddOtlpExporter(options => options.Endpoint = endpoint))
            .WithTracing(tracing => tracing
                .AddSource(CrystalBallDiagnostics.InstrumentationName)
                .AddOtlpExporter(options => options.Endpoint = endpoint));
    }

    public static IServiceCollection AddCrystalBallOrchestration<TImplementation>(this IServiceCollection services)
        where TImplementation : class, ICrystalBallOrchestrationService
    {
        services.AddScoped<ICrystalBallOrchestrationService, TImplementation>();
        return services;
    }
}
