using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace OMM.Shared.Finance;

public static class TradeCostServiceCollectionExtensions
{
    public static IServiceCollection AddSharedTradeCostServices(this IServiceCollection services)
    {
        services.TryAddScoped<ITradeCostScheduleSource, EmptyTradeCostScheduleSource>();
        services.TryAddScoped<TradeCostWorkflowService>();
        return services;
    }

    public static IServiceCollection AddDbTradeCostScheduleSource<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext, ITradeCostScheduleDbContext
    {
        services.AddScoped<ITradeCostScheduleSource, EfTradeCostScheduleSource<TDbContext>>();
        services.TryAddScoped<TradeCostWorkflowService>();
        return services;
    }
}
