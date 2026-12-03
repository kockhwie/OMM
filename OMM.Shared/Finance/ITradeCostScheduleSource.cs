using OMM.Shared.Models.Finance;

namespace OMM.Shared.Finance;

/// <summary>
/// Supplies effective-dated market fee rules and broker plans for a trade context.
/// Initial release may supply an empty catalog so members can enter actual fees manually.
/// </summary>
public interface ITradeCostScheduleSource
{
    Task<TradeCostScheduleCatalog> GetScheduleCatalogAsync(
        TradeScheduleQuery query,
        CancellationToken cancellationToken = default);
}

public sealed class EmptyTradeCostScheduleSource : ITradeCostScheduleSource
{
    public Task<TradeCostScheduleCatalog> GetScheduleCatalogAsync(
        TradeScheduleQuery query,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(TradeCostScheduleCatalog.Empty);
}

public sealed class InMemoryTradeCostScheduleSource(TradeCostScheduleCatalog catalog) : ITradeCostScheduleSource
{
    public Task<TradeCostScheduleCatalog> GetScheduleCatalogAsync(
        TradeScheduleQuery query,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(catalog);
}
