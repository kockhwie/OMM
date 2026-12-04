using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OMM.Public.Components;
using OMM.Public.Components.Account;
using OMM.Public.Data;
using OMM.Public.Services;
using OMM.Public.Services.CrystalBall;
using OMM.Shared.Database;
using OMM.Shared.Infrastructure;
using OMM.Shared.Infrastructure.Email;
using OMM.Shared.Infrastructure.Settings;
using OMM.Shared.DecisionSupport;
using OMM.Shared.Finance;
using OMM.Shared.Inquiry;
using OMM.Shared.Prompts;
using OMM.Shared.Subscription;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<IMineRepository, MineRepository>();
builder.Services.AddScoped<DatabaseMineService>();
builder.Services.AddScoped<DividendReceiptService>();
builder.Services.AddDbTradeCostScheduleSource<ApplicationDbContext>();
builder.Services.AddDbEffectiveDatedFxRateSource<ApplicationDbContext>();
builder.Services.AddSharedTradeCostServices();
builder.Services.AddScoped<StockTradeService>();
builder.Services.AddScoped<StockHoldingValuationService>();
builder.Services.AddScoped<MemberRecordService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<DashboardQueryService>();
builder.Services.AddScoped<PortfolioCurrencyDisplayService>();
builder.Services.AddScoped<IMinerProfileService, MinerProfileService>();
builder.Services.AddScoped<ICurrentMemberSubscriptionHistoryService, CurrentMemberSubscriptionHistoryService>();
builder.Services.AddScoped<IOnboardingService, OnboardingService>();
builder.Services.AddScoped<PublicMemberMigrationService>();
builder.Services.AddScoped<ISubscriptionDbContextFactory, PublicSubscriptionDbContextFactory>();
builder.Services.AddScoped<IInquiryCaptureService, InquiryCaptureService>();
builder.Services.AddScoped<IInquiryAnalyticsService, InquiryAnalyticsService>();
// NOTE: AddSharedInquiryServices is called after AddDbContextFactory<ApplicationDbContext>
// (below) so that PersistKeysToDbContext<ApplicationDbContext> can resolve the context.
builder.Services.AddSharedSubscriptionServices();
builder.Services.AddSharedPromptServices();
builder.Services.AddScoped<ISubscriptionNotificationDispatcher, PublicSubscriptionNotificationDispatcher>();
builder.Services.AddScoped<IDecisionPathwayStore, EfDecisionPathwayStore>();
builder.Services.AddScoped<IDecisionSignalCatalog, EfDecisionSignalCatalog>();
builder.Services.AddScoped<IPortfolioContextProvider, PortfolioContextProvider>();
builder.Services.AddScoped<OMM.Shared.CrystalBall.ICrystalBallJobService, OMM.Public.Services.CrystalBall.CrystalBallJobService>();
builder.Services.AddScoped<OMM.Shared.CrystalBall.ICrystalBallRetrievalService, OMM.Public.Services.CrystalBall.CrystalBallRetrievalService>();
builder.Services.AddMemoryCache();
builder.Services.AddDatabaseAvailability();
builder.Services.AddDatabaseAlerting(builder.Configuration);

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

var authBuilder = builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    });
authBuilder.AddIdentityCookies();

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (string.IsNullOrWhiteSpace(googleClientId))
{
    googleClientId = builder.Configuration["ClientId"];
}

if (string.IsNullOrWhiteSpace(googleClientSecret))
{
    googleClientSecret = builder.Configuration["ClientSecret"];
}

var googleAuthenticationConfigured = !string.IsNullOrWhiteSpace(googleClientId)
    && !string.IsNullOrWhiteSpace(googleClientSecret);

if (googleAuthenticationConfigured)
{
    authBuilder.AddGoogle(options =>
    {
        options.ClientId = googleClientId!;
        options.ClientSecret = googleClientSecret!;
    });
}

builder.Services.AddAuthorizationBuilder(); // Non-Admin

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString ?? string.Empty, npgsqlOptions =>
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null)));
builder.Services.AddSafeNpgsqlDataSource(connectionString);
builder.Services.AddDatabaseAvailabilityMonitor();

// Register inquiry services after ApplicationDbContext is registered so that
// PersistKeysToDbContext<ApplicationDbContext> can locate the context in DI.
// On Render Docker (free tier), the container filesystem is ephemeral � keys survive
// restarts/redeploys because they are stored in the shared PostgreSQL "DataProtectionKeys" table.
// Both OMM.Public (writes encrypted inquiry messages) and OMM.Admin (decrypts them) share
// the same key ring via DB, with no mounted disk required.
builder.Services.AddSharedInquiryServices(
    builder.Configuration,
    builder.Environment,
    configureKeyPersistence: dp => dp.PersistKeysToDbContext<ApplicationDbContext>());
builder.Services.AddOptions<StockLookupOptions>()
    .Bind(builder.Configuration.GetSection("StockLookup"))
    .Validate(options => options.CacheDays > 0, "StockLookup:CacheDays must be greater than zero.")
    .ValidateOnStart();
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = true;
        options.User.RequireUniqueEmail = true;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSharedIdentityEmail<ApplicationUser>(builder.Configuration);
builder.Services.AddSharedDecisionSupport(builder.Configuration);
builder.Services.AddCrystalBallOrchestration<OMM.Public.Services.CrystalBall.CrystalBallOrchestrationService>();
builder.Services.AddSharedSystemSettings();
builder.Services.AddSingleton<IKlseStockLookupService, KlseStockLookupService>();

var app = builder.Build();

if (app.Logger.IsEnabled(LogLevel.Information))
{
    app.Logger.LogInformation(
        "Google external authentication {GoogleAuthenticationStatus}. Client ID configured: {ClientIdConfigured}; client secret configured: {ClientSecretConfigured}.",
        googleAuthenticationConfigured ? "registered" : "not registered",
        !string.IsNullOrWhiteSpace(googleClientId),
        !string.IsNullOrWhiteSpace(googleClientSecret));
}

app.UseForwardedHeaders();

await app.TryInitializeDatabaseAsync<ApplicationDbContext>(async services =>
{
    if (app.Environment.IsDevelopment())
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        var stockDataPath = Path.Combine(
            app.Environment.ContentRootPath,
            "wwwroot",
            "data",
            "klse-stocks.json");

        await StockDataSeeder.SeedAsync(dbContext, stockDataPath);
    }
});

await using (var scope = app.Services.CreateAsyncScope())
{
    var profileMigration = scope.ServiceProvider.GetRequiredService<PublicMemberMigrationService>();
    try
    {
        await profileMigration.EnsureMinerProfilesAsync();
        await profileMigration.EnsureStandardSubscriptionsAsync();
    }
    catch (Exception exception)
    {
        app.Logger.LogError(exception, "Unable to ensure Public miner profiles for existing Identity users.");
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseDatabaseFailureNotifications("OMM.Public");
app.UseDatabaseAvailabilityPage();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapGet("/img/stocks/{stockId:int}", async (
    int stockId,
    IDbContextFactory<ApplicationDbContext> contextFactory,
    CancellationToken cancellationToken) =>
{
    await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
    var logo = await db.StockLogoAssets.AsNoTracking()
        .Where(item => item.StockId == stockId)
        .Select(item => new { item.ImageData, item.ContentType })
        .SingleOrDefaultAsync(cancellationToken);
    return logo is null
        ? Results.NotFound()
        : Results.File(logo.ImageData, logo.ContentType);
}).AllowAnonymous();

app.MapRazorComponents<OMM.Public.Components.App>()
    .AddInteractiveServerRenderMode();

app.MapDatabaseHealthCheck();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();
app.MapCrystalBallApi();

app.Run();
