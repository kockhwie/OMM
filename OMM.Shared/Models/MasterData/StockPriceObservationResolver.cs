namespace OMM.Shared.Models.MasterData;

public static class StockPriceObservationResolver
{
    public static StockPriceObservation? Resolve(
        IEnumerable<StockPriceObservation> observations,
        int stockId,
        DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(observations);

        return observations
            .Where(observation => observation.StockId == stockId
                && !observation.IsDeleted
                && observation.AsOfDate <= asOfDate)
            .OrderByDescending(observation => observation.AsOfDate)
            .ThenByDescending(observation => observation.CreatedAt)
            .ThenByDescending(observation => observation.Id)
            .FirstOrDefault();
    }
}
