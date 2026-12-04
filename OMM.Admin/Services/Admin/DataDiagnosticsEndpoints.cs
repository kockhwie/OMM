using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using OMM.Admin.Data;

namespace OMM.Admin.Services.Admin;

public static class DataDiagnosticsEndpoints
{
    public static IEndpointRouteBuilder MapDataDiagnosticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/admin/api/data-diagnostics", async (
                IDbContextFactory<MasterDataDbContext> masterDataFactory,
                IDbContextFactory<PublicMemberDbContext> memberFactory,
                CancellationToken cancellationToken) =>
            {
                await using var masterData = await masterDataFactory.CreateDbContextAsync(cancellationToken);
                await using var members = await memberFactory.CreateDbContextAsync(cancellationToken);

                var referenceData = new
                {
                    Countries = await masterData.Countries.CountAsync(cancellationToken),
                    Exchanges = await masterData.Exchanges.CountAsync(cancellationToken),
                    Markets = await masterData.Markets.CountAsync(cancellationToken),
                    Sectors = await masterData.Sectors.CountAsync(cancellationToken),
                    SubSectors = await masterData.SubSectors.CountAsync(cancellationToken),
                    Stocks = await masterData.Stocks.CountAsync(cancellationToken),
                    StockAliases = await masterData.StockAliases.CountAsync(cancellationToken),
                    ActiveCrystalBallMappings = await masterData.CrystalBallStockSectorMappings
                        .CountAsync(mapping => mapping.IsActive && !mapping.IsDeleted, cancellationToken),
                    MarketTradeFeeRules = await masterData.MarketTradeFeeRules.CountAsync(cancellationToken),
                    BrokerFeePlans = await masterData.BrokerFeePlans.CountAsync(cancellationToken)
                };

                var memberData = new
                {
                    MemberAccounts = await members.Users.CountAsync(cancellationToken),
                    MemberProfiles = await members.MemberProfiles.CountAsync(cancellationToken)
                };

                var portfolioTables = await ReadPortfolioTableHealthAsync(members, cancellationToken);

                return Results.Ok(new
                {
                    GeneratedAtUtc = DateTimeOffset.UtcNow,
                    ReferenceData = referenceData,
                    MemberData = memberData,
                    PortfolioTables = portfolioTables
                });
            })
            .RequireAuthorization("RequireAdminRole")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .WithName("GetAdminDataDiagnostics");

        return endpoints;
    }

    private static async Task<IReadOnlyDictionary<string, PortfolioTableHealth>> ReadPortfolioTableHealthAsync(
        DbContext context,
        CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var tables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Mine"] = "public.\"Mine\"",
            ["MinePosition"] = "public.\"MinePosition\"",
            ["StockTrade"] = "public.\"StockTrade\"",
            ["StockHoldingValuation"] = "public.\"StockHoldingValuation\"",
            ["DividendReceipt"] = "public.\"DividendReceipt\""
        };

        var result = new Dictionary<string, PortfolioTableHealth>(StringComparer.Ordinal);
        foreach (var (name, qualifiedTableName) in tables)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT to_regclass('{qualifiedTableName}') IS NOT NULL, CASE WHEN to_regclass('{qualifiedTableName}') IS NULL THEN 0 ELSE (SELECT COUNT(*) FROM {qualifiedTableName}) END;";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException($"Could not inspect portfolio table '{name}'.");
            }

            result[name] = new PortfolioTableHealth(
                reader.GetBoolean(0),
                reader.GetInt64(1));
        }

        return result;
    }

    private sealed record PortfolioTableHealth(bool Exists, long RowCount);
}
