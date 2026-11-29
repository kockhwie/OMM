using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Shared.CrystalBall;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class AiModelCircuitBreakerResilienceTests
{
    [Fact]
    public void TryAcquire_OpensAfterThresholdAndAllowsSingleRecoveryProbe()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.Parse("2026-01-01T00:00:00Z"));
        var options = new CrystalBallAiOptions
        {
            CircuitBreaker = new CircuitBreakerOptions
            {
                ProviderFailureThreshold = 1,
                FailureWindowSeconds = 60,
                OpenDurationSeconds = 10
            }
        };
        var breaker = new AiModelCircuitBreaker(
            Options.Create(options),
            clock,
            NullLogger<AiModelCircuitBreaker>.Instance);

        var firstRequest = breaker.TryAcquire("test-model");
        Assert.NotNull(firstRequest);
        firstRequest.RecordFailure(AiCircuitFailureCategory.ProviderAvailability);
        Assert.Null(breaker.TryAcquire("test-model"));

        clock.Advance(TimeSpan.FromSeconds(10));
        var probe = breaker.TryAcquire("test-model");
        Assert.NotNull(probe);
        Assert.Null(breaker.TryAcquire("test-model"));

        probe.RecordSuccess();
        var recoveredRequest = breaker.TryAcquire("test-model");
        Assert.NotNull(recoveredRequest);
        recoveredRequest.Dispose();
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now += duration;
    }
}
