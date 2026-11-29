using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace OMM.Shared.CrystalBall;

public sealed class CrystalBallRuntimeControls
{
    public bool ProviderDisabled { get; init; }
    public HashSet<string> DisabledModels { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> PrimaryModelOverrides { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public interface ICrystalBallRuntimeControlService
{
    Task<CrystalBallRuntimeControls> GetAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(CrystalBallRuntimeControls controls, string? actorUserId, CancellationToken cancellationToken = default);
}

public sealed class CrystalBallRuntimeControlService(
    NpgsqlDataSource dataSource,
    IOptions<CrystalBallAiOptions> aiOptions,
    ILogger<CrystalBallRuntimeControlService> logger) : ICrystalBallRuntimeControlService
{
    public const string SystemSettingKey = "CrystalBall:RuntimeControls";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CrystalBallRuntimeControls> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT "Value"
            FROM public."SystemSetting"
            WHERE "Key" = @key
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("key", SystemSettingKey);

        var storedValue = await command.ExecuteScalarAsync(cancellationToken);
        if (storedValue is null or DBNull)
        {
            return new CrystalBallRuntimeControls();
        }

        try
        {
            var controls = JsonSerializer.Deserialize<CrystalBallRuntimeControls>(Convert.ToString(storedValue)!, JsonOptions)
                ?? throw new JsonException("Stored runtime controls were empty.");
            return NormalizeAndValidate(controls);
        }
        catch (JsonException exception)
        {
            logger.LogCritical(exception, "Crystal Ball runtime controls are invalid; refusing to run AI with unverified controls.");
            throw new InvalidDataException("Stored Crystal Ball runtime controls are invalid.", exception);
        }
    }

    public async Task SaveAsync(
        CrystalBallRuntimeControls controls,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var validatedControls = NormalizeAndValidate(controls);
        var serialized = JsonSerializer.Serialize(validatedControls, JsonOptions);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO public."SystemSetting" ("Key", "Value", "Description", "ModifiedAt", "ModifiedByUserId")
            VALUES (@key, @value, @description, CURRENT_TIMESTAMP, @actor)
            ON CONFLICT ("Key") DO UPDATE
            SET "Value" = EXCLUDED."Value",
                "Description" = EXCLUDED."Description",
                "ModifiedAt" = CURRENT_TIMESTAMP,
                "ModifiedByUserId" = EXCLUDED."ModifiedByUserId";
            """;
        command.Parameters.AddWithValue("key", SystemSettingKey);
        command.Parameters.AddWithValue("value", serialized);
        command.Parameters.AddWithValue("description", "Crystal Ball provider, model, and primary-route runtime overrides.");
        command.Parameters.AddWithValue("actor", (object?)actorUserId ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private CrystalBallRuntimeControls NormalizeAndValidate(CrystalBallRuntimeControls controls)
    {
        var configuredModels = aiOptions.Value.ModelRouting.Values
            .SelectMany(routing => routing.Fallbacks.Append(routing.Primary))
            .Where(model => !string.IsNullOrWhiteSpace(model))
            .Select(model => model.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var disabledModels = controls.DisabledModels
            .Where(model => !string.IsNullOrWhiteSpace(model))
            .Select(model => model.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (disabledModels.Any(model => !configuredModels.Contains(model)))
        {
            throw new InvalidDataException("Runtime controls contain a model that is not configured for Crystal Ball.");
        }

        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (purpose, model) in controls.PrimaryModelOverrides)
        {
            if (!Enum.TryParse<AiPurpose>(purpose, ignoreCase: true, out var parsedPurpose) ||
                !aiOptions.Value.ModelRouting.TryGetValue(parsedPurpose.ToString(), out var routing) ||
                string.IsNullOrWhiteSpace(model) ||
                !routing.Fallbacks.Append(routing.Primary).Any(configured =>
                    string.Equals(configured, model.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidDataException($"Runtime controls contain an invalid primary model override for purpose '{purpose}'.");
            }

            overrides[parsedPurpose.ToString()] = model.Trim();
        }

        return new CrystalBallRuntimeControls
        {
            ProviderDisabled = controls.ProviderDisabled,
            DisabledModels = disabledModels,
            PrimaryModelOverrides = overrides
        };
    }
}