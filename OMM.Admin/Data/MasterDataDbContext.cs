using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OMM.Shared.DecisionSupport;
using OMM.Shared.CrystalBall;
using OMM.Shared.Finance;
using OMM.Shared.Models;
using OMM.Shared.Models.Finance;
using OMM.Shared.Models.MasterData;
using OMM.Shared.Models.Phase5;
using OMM.Shared.Subscription;

namespace OMM.Admin.Data;

// MasterDataDbContext implements IDataProtectionKeyContext so that OMM.Admin can read
// the same DataProtectionKeys table that OMM.Public writes to. Both apps must share the
// same key ring to encrypt (Public) and decrypt (Admin) inquiry raw messages.
// The table lives in the public PostgreSQL schema alongside shared application data.
public class MasterDataDbContext(DbContextOptions<MasterDataDbContext> options) : DbContext(options), ISubscriptionDbContext, IDataProtectionKeyContext, ITradeCostScheduleDbContext, IFxRateDbContext
{
    // Data Protection key ring — shared with OMM.Public via the public schema DataProtectionKeys table.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<FxRateEntity> FxRates => Set<FxRateEntity>();
    public DbSet<Exchange> Exchanges => Set<Exchange>();
    public DbSet<Market> Markets => Set<Market>();
    public DbSet<Sector> Sectors => Set<Sector>();
    public DbSet<SubSector> SubSectors => Set<SubSector>();
    public DbSet<Institution> Institutions => Set<Institution>();
    public DbSet<Stock> Stocks => Set<Stock>();
    public DbSet<StockLogoAsset> StockLogoAssets => Set<StockLogoAsset>();
    public DbSet<StockAlias> StockAliases => Set<StockAlias>();
    public DbSet<StockCatalogImportBatch> StockCatalogImportBatches => Set<StockCatalogImportBatch>();
    public DbSet<StockCatalogImportChange> StockCatalogImportChanges => Set<StockCatalogImportChange>();
    public DbSet<StockPriceObservation> StockPriceObservations => Set<StockPriceObservation>();
    public DbSet<DividendDistribution> DividendDistributions => Set<DividendDistribution>();
    public DbSet<DividendDistributionComponent> DividendDistributionComponents => Set<DividendDistributionComponent>();
    public DbSet<DividendTaxTreatmentRule> DividendTaxTreatmentRules => Set<DividendTaxTreatmentRule>();
    public DbSet<MarketTradeFeeRuleEntity> MarketTradeFeeRules => Set<MarketTradeFeeRuleEntity>();
    public DbSet<BrokerFeePlanEntity> BrokerFeePlans => Set<BrokerFeePlanEntity>();
    public DbSet<BrokerFeePlanRuleEntity> BrokerFeePlanRules => Set<BrokerFeePlanRuleEntity>();
    public DbSet<BrokerFeePlanMarketOverrideEntity> BrokerFeePlanMarketOverrides => Set<BrokerFeePlanMarketOverrideEntity>();
    public DbSet<CrystalBallStockSectorMapping> CrystalBallStockSectorMappings => Set<CrystalBallStockSectorMapping>();
    public DbSet<SignalTemplate> DecisionSignalTemplates => Set<SignalTemplate>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AiPromptMode> AiPromptModes => Set<AiPromptMode>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<MemberSubscription> MemberSubscriptions => Set<MemberSubscription>();
    public DbSet<SubscriptionUpgradeRequest> SubscriptionUpgradeRequests => Set<SubscriptionUpgradeRequest>();
    public DbSet<SubscriptionChangeEvent> SubscriptionChangeEvents => Set<SubscriptionChangeEvent>();
    public DbSet<SubscriptionDowngradeEvent> SubscriptionDowngradeEvents => Set<SubscriptionDowngradeEvent>();
    public DbSet<SubscriptionLifecycleJobRun> SubscriptionLifecycleJobRuns => Set<SubscriptionLifecycleJobRun>();
    public DbSet<AiPromptVersion> AiPromptVersions => Set<AiPromptVersion>();
    public DbSet<AiPromptAuditEvent> AiPromptAuditEvents => Set<AiPromptAuditEvent>();
    public DbSet<InquiryPurpose> InquiryPurposes => Set<InquiryPurpose>();
    public DbSet<InquirySession> InquirySessions => Set<InquirySession>();
    public DbSet<InquiryTurn> InquiryTurns => Set<InquiryTurn>();
    public DbSet<InquiryRawMessage> InquiryRawMessages => Set<InquiryRawMessage>();
    public DbSet<InquiryEntityLink> InquiryEntityLinks => Set<InquiryEntityLink>();
    public DbSet<InquirySelectionEvent> InquirySelectionEvents => Set<InquirySelectionEvent>();
    public DbSet<InquiryOutcome> InquiryOutcomes => Set<InquiryOutcome>();
    public DbSet<InquiryTelemetryEvent> InquiryTelemetryEvents => Set<InquiryTelemetryEvent>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        SharedFeatureModelConfiguration.Configure(modelBuilder);
        CrystalBallModelConfiguration.ConfigureStockSectorMappings(modelBuilder);
        SecurityFinanceModelConfiguration.Configure(modelBuilder);
        StockCatalogImportModelConfiguration.Configure(modelBuilder);
        StockPriceObservationModelConfiguration.Configure(modelBuilder);

        modelBuilder.Entity<SignalTemplate>(entity =>
        {
            entity.ToTable("DecisionSignalTemplate", "public");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasMaxLength(100);
            entity.Property(e => e.Category).HasConversion<string>().HasMaxLength(40);
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(600).IsRequired();
            entity.Property(e => e.SampleQuery).HasMaxLength(1000).IsRequired();
            entity.Property(e => e.DefaultSecurity).HasMaxLength(200).IsRequired();
            entity.Property(e => e.DefaultSector).HasMaxLength(200).IsRequired();
            entity.Property(e => e.DefaultConcern).HasMaxLength(60).IsRequired();
            entity.Property(e => e.DefaultScope).HasMaxLength(60).IsRequired();
            entity.Property(e => e.DefaultObjective).HasMaxLength(60).IsRequired();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.CreatedByUserId).HasColumnType("text");
            entity.Property(e => e.ModifiedByUserId).HasColumnType("text");
            entity.Property(e => e.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasIndex(e => new { e.IsActive, e.SortOrder });
        });

        modelBuilder.Entity<Country>(entity =>
        {
            entity.ToTable("Country", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasMany(e => e.Exchanges).WithOne(e => e.Country).HasForeignKey(e => e.CountryId);
            entity.HasMany(e => e.Sectors).WithOne(e => e.Country).HasForeignKey(e => e.CountryId);
            entity.HasMany(e => e.Institutions).WithOne(e => e.Country).HasForeignKey(e => e.CountryId);
        });

        modelBuilder.Entity<Currency>(entity =>
        {
            entity.ToTable("Currency", "public");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).HasMaxLength(3).IsRequired();
            entity.Property(e => e.Name_EN).IsRequired();
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<Exchange>(entity =>
        {
            entity.ToTable("Exchange", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasMany(e => e.Markets).WithOne(e => e.Exchange).HasForeignKey(e => e.ExchangeId);
        });

        modelBuilder.Entity<Market>(entity =>
        {
            entity.ToTable("Market", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasMany(e => e.Stocks).WithOne(e => e.Market).HasForeignKey(e => e.MarketId);
        });

        modelBuilder.Entity<Sector>(entity =>
        {
            entity.ToTable("Sector", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasMany(e => e.SubSectors).WithOne(e => e.Sector).HasForeignKey(e => e.SectorId);
            entity.HasMany(e => e.Stocks).WithOne(e => e.Sector).HasForeignKey(e => e.SectorId);
        });

        modelBuilder.Entity<SubSector>(entity =>
        {
            entity.ToTable("SubSector", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasMany(e => e.Stocks).WithOne(e => e.SubSector).HasForeignKey(e => e.SubSectorId);
        });

        modelBuilder.Entity<Institution>(entity =>
        {
            entity.ToTable("Institution", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);

            // Admin identity is stored in the 'admin' schema. Audit user IDs
            // are plain strings because public master data cannot reference
            // either application's identity table safely.
            entity.Property(e => e.CreatedByUserId).HasColumnType("text");
            entity.Property(e => e.ModifiedByUserId).HasColumnType("text");
            entity.Property(e => e.DeletedByUserId).HasColumnType("text");
        });

        modelBuilder.Entity<Stock>(entity =>
        {
            entity.ToTable("Stock", "public");
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.Property(e => e.SecurityType).HasConversion<string>().HasMaxLength(40).HasDefaultValue(StockSecurityType.Unclassified);
            entity.Property(e => e.CompanyWebsite).HasMaxLength(2048);
            entity.Property(e => e.ListingChangeNote).HasMaxLength(500);
            entity.Property(e => e.LastIdentityCorrectionNote).HasMaxLength(500);
            entity.Property(e => e.WarrantExercisePrice).HasPrecision(18, 6);
            entity.Property(e => e.WarrantConversionRatio).HasPrecision(18, 8);
            entity.HasOne(e => e.SuccessorStock).WithMany().HasForeignKey(e => e.SuccessorStockId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.WarrantUnderlyingStock).WithMany().HasForeignKey(e => e.WarrantUnderlyingStockId).OnDelete(DeleteBehavior.NoAction);

            // Audit userId columns are plain strings — no FK to AspNetUsers.
            // Identity lives in the 'admin' schema (ApplicationDbContext) and
            // MasterDataDbContext must not generate a cross-schema FK constraint.
            entity.Property(e => e.CreatedByUserId).HasColumnType("text");
            entity.Property(e => e.ModifiedByUserId).HasColumnType("text");
            entity.Property(e => e.DeletedByUserId).HasColumnType("text");
        });

        modelBuilder.Entity<StockLogoAsset>(entity =>
        {
            entity.ToTable("StockLogoAsset", "public", table =>
            {
                table.HasCheckConstraint(
                    "CK_StockLogoAsset_ContentType",
                    "\"ContentType\" IN ('image/jpeg', 'image/png')");
                table.HasCheckConstraint(
                    "CK_StockLogoAsset_ImageData_Size",
                    $"octet_length(\"ImageData\") <= {StockLogoAsset.MaximumImageBytes}");
            });
            entity.HasKey(logo => logo.StockId);
            entity.Property(logo => logo.ImageData).HasColumnType("bytea").IsRequired();
            entity.Property(logo => logo.ContentType).HasMaxLength(32).IsRequired();
            entity.Property(logo => logo.UpdatedAt).IsRequired();
            entity.HasOne<Stock>().WithOne()
                .HasForeignKey<StockLogoAsset>(logo => logo.StockId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("SystemSetting", "public");
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Value).HasColumnType("text").IsRequired();
            entity.Property(e => e.Description).HasColumnType("text");
            entity.Property(e => e.ModifiedByUserId).HasColumnType("text");
        });
    }
}
