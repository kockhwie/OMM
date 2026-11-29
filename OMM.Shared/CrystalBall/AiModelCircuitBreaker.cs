using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OMM.Shared.CrystalBall;

public enum AiCircuitFailureCategory
{
    ProviderAvailability,
    SafetyRefusal,
    SchemaValidation,
    LatencyBreach,
    EmptyResponse
}

public enum AiCircuitState
{
    Closed,
    Open,
    HalfOpen
}

public interface IAiModelCircuitBreaker
{
    AiModelCircuitPermit? TryAcquire(string model);
    void RecordFailure(string model, AiCircuitFailureCategory category);
}

public sealed class AiModelCircuitBreaker(
    IOptions<CrystalBallAiOptions> options,
    TimeProvider timeProvider,
    ILogger<AiModelCircuitBreaker> logger) : IAiModelCircuitBreaker
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, ModelCircuit> _circuits = new(StringComparer.OrdinalIgnoreCase);
    private readonly CircuitBreakerOptions _options = options.Value.CircuitBreaker;

    public AiModelCircuitPermit? TryAcquire(string model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        lock (_gate)
        {
            var circuit = GetCircuit(model);
            RefreshState(model, circuit);

            if (circuit.State == AiCircuitState.Open)
            {
                return null;
            }

            var isProbe = circuit.State == AiCircuitState.HalfOpen;
            if (isProbe && circuit.HalfOpenRequestsInFlight >= 1)
            {
                return null;
            }

            if (isProbe)
            {
                circuit.HalfOpenRequestsInFlight++;
            }

            return new AiModelCircuitPermit(this, model, isProbe);
        }
    }

    public void RecordFailure(string model, AiCircuitFailureCategory category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        lock (_gate)
        {
            var circuit = GetCircuit(model);
            RefreshState(model, circuit);
            RecordFailureCore(model, circuit, category, isProbe: false);
        }
    }

    internal void CompletePermit(string model, bool isProbe, AiCircuitFailureCategory? failureCategory, bool succeeded)
    {
        lock (_gate)
        {
            var circuit = GetCircuit(model);
            if (isProbe)
            {
                circuit.HalfOpenRequestsInFlight = Math.Max(0, circuit.HalfOpenRequestsInFlight - 1);
            }

            if (failureCategory is AiCircuitFailureCategory category)
            {
                RecordFailureCore(model, circuit, category, isProbe);
                return;
            }

            if (succeeded && isProbe && circuit.State == AiCircuitState.HalfOpen)
            {
                circuit.State = AiCircuitState.Closed;
                circuit.OpenUntil = null;
                circuit.Failures.Clear();
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("Crystal Ball AI circuit for model {Model} closed after a successful probe.", model);
                }
            }
        }
    }

    internal void ReleasePermit(string model, bool isProbe)
    {
        if (!isProbe)
        {
            return;
        }

        lock (_gate)
        {
            var circuit = GetCircuit(model);
            if (circuit.State == AiCircuitState.HalfOpen)
            {
                circuit.HalfOpenRequestsInFlight = Math.Max(0, circuit.HalfOpenRequestsInFlight - 1);
            }
        }
    }

    private void RecordFailureCore(string model, ModelCircuit circuit, AiCircuitFailureCategory category, bool isProbe)
    {
        var now = timeProvider.GetUtcNow();
        if (isProbe || circuit.State == AiCircuitState.HalfOpen)
        {
            OpenCircuit(model, circuit, now, category);
            return;
        }

        if (circuit.State == AiCircuitState.Open)
        {
            return;
        }

        PruneFailures(circuit, now);
        if (!circuit.Failures.TryGetValue(category, out var failures))
        {
            failures = new Queue<DateTimeOffset>();
            circuit.Failures.Add(category, failures);
        }

        failures.Enqueue(now);
        if (failures.Count >= GetThreshold(category))
        {
            OpenCircuit(model, circuit, now, category);
        }
    }

    private void RefreshState(string model, ModelCircuit circuit)
    {
        if (circuit.State == AiCircuitState.Open && circuit.OpenUntil <= timeProvider.GetUtcNow())
        {
            circuit.State = AiCircuitState.HalfOpen;
            circuit.HalfOpenRequestsInFlight = 0;
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Crystal Ball AI circuit for model {Model} entered half-open state.", model);
            }
        }
    }

    private void OpenCircuit(string model, ModelCircuit circuit, DateTimeOffset now, AiCircuitFailureCategory category)
    {
        circuit.State = AiCircuitState.Open;
        circuit.OpenUntil = now.AddSeconds(Math.Clamp(_options.OpenDurationSeconds, 1, 3600));
        circuit.HalfOpenRequestsInFlight = 0;
        logger.LogWarning(
            "Crystal Ball AI circuit opened for model {Model} after {FailureCategory}; retry after {OpenUntil}.",
            model, category, circuit.OpenUntil);
    }

    private void PruneFailures(ModelCircuit circuit, DateTimeOffset now)
    {
        var windowStart = now.AddSeconds(-Math.Clamp(_options.FailureWindowSeconds, 1, 3600));
        foreach (var failures in circuit.Failures.Values)
        {
            while (failures.TryPeek(out var occurredAt) && occurredAt < windowStart)
            {
                failures.Dequeue();
            }
        }
    }

    private int GetThreshold(AiCircuitFailureCategory category) => Math.Max(1, category switch
    {
        AiCircuitFailureCategory.ProviderAvailability => _options.ProviderFailureThreshold,
        AiCircuitFailureCategory.SafetyRefusal => _options.SafetyRefusalThreshold,
        AiCircuitFailureCategory.SchemaValidation => _options.SchemaFailureThreshold,
        AiCircuitFailureCategory.LatencyBreach => _options.LatencyBreachThreshold,
        AiCircuitFailureCategory.EmptyResponse => _options.ProviderFailureThreshold,
        _ => _options.ProviderFailureThreshold
    });

    private ModelCircuit GetCircuit(string model)
    {
        if (!_circuits.TryGetValue(model, out var circuit))
        {
            circuit = new ModelCircuit();
            _circuits.Add(model, circuit);
        }

        return circuit;
    }

    private sealed class ModelCircuit
    {
        public AiCircuitState State { get; set; } = AiCircuitState.Closed;
        public DateTimeOffset? OpenUntil { get; set; }
        public int HalfOpenRequestsInFlight { get; set; }
        public Dictionary<AiCircuitFailureCategory, Queue<DateTimeOffset>> Failures { get; } = [];
    }
}

public sealed class AiModelCircuitPermit : IDisposable
{
    private readonly AiModelCircuitBreaker _owner;
    private readonly string _model;
    private readonly bool _isProbe;
    private bool _isCompleted;

    internal AiModelCircuitPermit(AiModelCircuitBreaker owner, string model, bool isProbe)
    {
        _owner = owner;
        _model = model;
        _isProbe = isProbe;
    }

    public void RecordSuccess()
    {
        if (_isCompleted)
        {
            return;
        }

        _isCompleted = true;
        _owner.CompletePermit(_model, _isProbe, failureCategory: null, succeeded: true);
    }

    public void RecordFailure(AiCircuitFailureCategory category)
    {
        if (_isCompleted)
        {
            return;
        }

        _isCompleted = true;
        _owner.CompletePermit(_model, _isProbe, category, succeeded: false);
    }

    public void Dispose()
    {
        if (_isCompleted)
        {
            return;
        }

        _isCompleted = true;
        _owner.ReleasePermit(_model, _isProbe);
    }
}