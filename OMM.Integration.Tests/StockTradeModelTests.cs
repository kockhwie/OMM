using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Shared.Models.MasterData;

namespace OMM.Integration.Tests;

public sealed class StockTradeModelTests
{
    private static IModel CreateModel()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        using var context = new ApplicationDbContext(options);
        return context.Model;
    }

    [Fact]
    public void StockTrade_uses_decimal_quantity_snapshot_fields_and_expected_relationships()
    {
        var model = CreateModel();
        var trade = model.FindEntityType(typeof(StockTradeEntity))!;

        var quantity = trade.FindProperty(nameof(StockTradeEntity.Quantity))!;
        Assert.Equal(typeof(decimal), quantity.ClrType);
        Assert.Equal(20, quantity.GetPrecision());
        Assert.Equal(8, quantity.GetScale());

        var stockId = trade.FindProperty(nameof(StockTradeEntity.StockId))!;
        Assert.True(stockId.IsNullable);
        Assert.Contains(trade.GetForeignKeys(), fk =>
            fk.Properties.Contains(stockId)
            && fk.PrincipalEntityType.ClrType == typeof(Stock)
            && fk.DeleteBehavior == DeleteBehavior.Restrict);

        var mineId = trade.FindProperty(nameof(StockTradeEntity.MineId))!;
        Assert.True(mineId.IsNullable);
        Assert.Contains(trade.GetForeignKeys(), fk =>
            fk.Properties.Contains(mineId)
            && fk.PrincipalEntityType.ClrType == typeof(MineEntity)
            && fk.DeleteBehavior == DeleteBehavior.SetNull);

        var userFk = trade.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(ApplicationUser));
        Assert.Equal(nameof(UserOwnedEntity.UserId), userFk.Properties.Single().Name);

        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.AppliedFxRate)));
        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.FxRateDate)));
        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.FxTargetCurrencyCode)));
        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.FxSourceKind)));
        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.ConvertedNetAmount)));
        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.VoidedAt)));
        Assert.NotNull(trade.FindProperty(nameof(StockTradeEntity.VoidReason)));
        Assert.NotEmpty(trade.GetDeclaredQueryFilters());
    }

    [Fact]
    public void StockTradeFeeLine_is_user_owned_and_cascades_from_user_and_trade_key()
    {
        var model = CreateModel();
        var line = model.FindEntityType(typeof(StockTradeFeeLineEntity))!;

        var tradeFk = line.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(StockTradeEntity));
        Assert.Equal([nameof(StockTradeFeeLineEntity.UserId), nameof(StockTradeFeeLineEntity.StockTradeId)],
            tradeFk.Properties.Select(p => p.Name).ToArray());
        Assert.Equal(DeleteBehavior.Cascade, tradeFk.DeleteBehavior);

        Assert.NotNull(line.FindProperty(nameof(StockTradeFeeLineEntity.RuleCode)));
        Assert.NotNull(line.FindProperty(nameof(StockTradeFeeLineEntity.Label)));
        Assert.NotNull(line.FindProperty(nameof(StockTradeFeeLineEntity.CurrencyCode)));
        Assert.NotNull(line.FindProperty(nameof(StockTradeFeeLineEntity.SourceKind)));
        Assert.NotNull(line.FindProperty(nameof(StockTradeFeeLineEntity.IsOverridden)));
        Assert.NotEmpty(line.GetDeclaredQueryFilters());
    }
}
