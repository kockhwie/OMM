using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OMM.Public.Data.Entities;
using OMM.Shared.Models.Finance;
using OMM.Shared.Models.MasterData;

namespace OMM.Public.Data;

public partial class ApplicationDbContext
{
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<FxRateEntity> FxRates => Set<FxRateEntity>();
    public DbSet<MinerProfileEntity> MinerProfiles => Set<MinerProfileEntity>();
    public DbSet<MineEntity> Mines => Set<MineEntity>();
    public DbSet<MinePositionEntity> MinePositions => Set<MinePositionEntity>();
    public DbSet<ForeignCurrencyTransactionEntity> ForeignCurrencyTransactions => Set<ForeignCurrencyTransactionEntity>();
    public DbSet<BurdenEntity> Burdens => Set<BurdenEntity>();
    public DbSet<IncomeRecordEntity> IncomeRecords => Set<IncomeRecordEntity>();
    public DbSet<ExpenseEntity> Expenses => Set<ExpenseEntity>();
    public DbSet<GoalEntity> Goals => Set<GoalEntity>();
    public DbSet<GoalMineEntity> GoalMines => Set<GoalMineEntity>();
    public DbSet<NotificationEntity> Notifications => Set<NotificationEntity>();
    public DbSet<MineYieldHistoryEntity> MineYieldHistories => Set<MineYieldHistoryEntity>();
    public DbSet<DividendReceiptEntity> DividendReceipts => Set<DividendReceiptEntity>();
    public DbSet<DividendReceiptComponentEntity> DividendReceiptComponents => Set<DividendReceiptComponentEntity>();
    public DbSet<StockTradeEntity> StockTrades => Set<StockTradeEntity>();
    public DbSet<StockTradeFeeLineEntity> StockTradeFeeLines => Set<StockTradeFeeLineEntity>();
    public DbSet<StockHoldingValuationEntity> StockHoldingValuations => Set<StockHoldingValuationEntity>();

    partial void ConfigureMemberData(ModelBuilder modelBuilder)
    {
        ConfigureCurrency(modelBuilder);
        ConfigureMinerProfile(modelBuilder);
        ConfigureMine(modelBuilder);
        ConfigureMinePosition(modelBuilder);
        ConfigureForeignCurrencyTransaction(modelBuilder);
        ConfigureBurden(modelBuilder);
        ConfigureIncomeRecord(modelBuilder);
        ConfigureExpense(modelBuilder);
        ConfigureGoal(modelBuilder);
        ConfigureGoalMine(modelBuilder);
        ConfigureNotification(modelBuilder);
        ConfigureMineYieldHistory(modelBuilder);
        ConfigureDividendReceipt(modelBuilder);
        ConfigureDividendReceiptComponent(modelBuilder);
        ConfigureStockTrade(modelBuilder);
        ConfigureStockTradeFeeLine(modelBuilder);
        ConfigureStockHoldingValuation(modelBuilder);
    }

    private static void ConfigureCurrency(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Currency>(entity =>
        {
            entity.ToTable("Currency");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).HasMaxLength(3).IsRequired();
            entity.Property(e => e.Name_EN).IsRequired();
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<Currency>().HasData(
            new Currency { Id = 1, Code = "MYR", Name_EN = "Malaysian Ringgit", IsActive = true, CreatedAt = SeedDate },
            new Currency { Id = 2, Code = "SGD", Name_EN = "Singapore Dollar", IsActive = true, CreatedAt = SeedDate },
            new Currency { Id = 3, Code = "USD", Name_EN = "US Dollar", IsActive = true, CreatedAt = SeedDate },
            new Currency { Id = 4, Code = "EUR", Name_EN = "Euro", IsActive = true, CreatedAt = SeedDate });
    }

    private static void ConfigureMinerProfile(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MinerProfileEntity>(entity =>
        {
            entity.ToTable("MinerProfile");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.Email).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(200);
            entity.Property(e => e.Language).HasMaxLength(50);
            entity.Property(e => e.OnboardingStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(e => e.OnboardingStep).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(e => e.NotifyFdMaturity).HasDefaultValue(true);
            entity.Property(e => e.NotifyGoalMilestones).HasDefaultValue(true);
            entity.Property(e => e.NotifyDataFreshness).HasDefaultValue(true);
            entity.Property(e => e.NotifyDecisionReview).HasDefaultValue(true);
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasOne(e => e.User).WithOne().HasForeignKey<MinerProfileEntity>(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Country).WithMany().HasForeignKey(e => e.CountryId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureStockHoldingValuation(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockHoldingValuationEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "StockHoldingValuation");
            entity.ToTable("StockHoldingValuation", table =>
            {
                table.HasCheckConstraint("CK_StockHoldingValuation_Action", "\"Action\" IN ('PriceOverride','ResetToSharedReference')");
                table.HasCheckConstraint("CK_StockHoldingValuation_Price", "(\"Action\" = 'PriceOverride' AND \"PricePerShare\" > 0) OR (\"Action\" = 'ResetToSharedReference' AND \"PricePerShare\" IS NULL)");
            });
            entity.Property(e => e.Action).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(e => e.PricePerShare).HasPrecision(18, 6);
            entity.Property(e => e.NativeCurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(e => e.SourceReference).HasMaxLength(300);
            entity.Property(e => e.VoidReason).HasMaxLength(300);
            entity.HasIndex(e => new { e.UserId, e.MineId, e.ValuationDate, e.CreatedAt });
            entity.HasOne<MineEntity>().WithMany()
                .HasForeignKey(e => new { e.UserId, e.MineId })
                .HasPrincipalKey(e => new { e.UserId, e.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureForeignCurrencyTransaction(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ForeignCurrencyTransactionEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "ForeignCurrencyTransaction");
            entity.Property(e => e.TransactionType).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(e => e.ForeignAmount).HasPrecision(24, 8);
            entity.Property(e => e.MyrAmount).HasPrecision(18, 2);
            entity.Property(e => e.ExchangeRate).HasPrecision(18, 8);
            entity.Property(e => e.FeesMyr).HasPrecision(18, 2);
            entity.Property(e => e.Notes).HasMaxLength(300);
            entity.HasIndex(e => new { e.MineId, e.TransactionDate });
            entity.HasOne(e => e.Mine)
                .WithMany(e => e.ForeignCurrencyTransactions)
                .HasForeignKey(e => e.MineId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureMine(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MineEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "Mine");
            entity.Property(e => e.Name).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(32).IsRequired();
            entity.Property(e => e.CurrentValue).HasPrecision(18, 2);
            entity.Property(e => e.PurchaseCost).HasPrecision(18, 2);
            entity.Property(e => e.Growth).HasPrecision(18, 2);
            entity.Property(e => e.GrowthPct).HasPrecision(18, 4);
            entity.Property(e => e.MonthlyIncome).HasPrecision(18, 2);
            entity.Property(e => e.MetadataJson).HasColumnType("jsonb");
            entity.HasOne(e => e.Institution).WithMany().HasForeignKey(e => e.InstitutionId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.LinkedBurden).WithMany().HasForeignKey(e => e.LinkedBurdenId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureMinePosition(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MinePositionEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "MinePosition");
            entity.Property(e => e.Label).IsRequired();
            entity.Property(e => e.Principal).HasPrecision(18, 2);
            entity.Property(e => e.Rate).HasPrecision(18, 4);
            entity.Property(e => e.PurchasePrice).HasPrecision(18, 4);
            entity.HasIndex(e => e.MaturityDate);
            entity.HasOne(e => e.Mine).WithMany(e => e.Positions).HasForeignKey(e => e.MineId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Stock>().WithMany().HasForeignKey(e => e.StockId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureBurden(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BurdenEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "Burden");
            entity.Property(e => e.Name).IsRequired();
            entity.Property(e => e.Balance).HasPrecision(18, 2);
            entity.Property(e => e.OriginalAmount).HasPrecision(18, 2);
            entity.Property(e => e.InterestRate).HasPrecision(18, 4);
            entity.Property(e => e.MonthlyPayment).HasPrecision(18, 2);
            entity.HasIndex(e => e.MaturityDate);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.LinkedMine).WithMany().HasForeignKey(e => e.LinkedMineId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureIncomeRecord(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IncomeRecordEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "IncomeRecord");
            entity.Property(e => e.Source).IsRequired();
            entity.Property(e => e.Amount).HasPrecision(18, 2);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Mine).WithMany().HasForeignKey(e => e.MineId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureExpense(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExpenseEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "Expense");
            entity.Property(e => e.Name).IsRequired();
            entity.Property(e => e.Amount).HasPrecision(18, 2);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureGoal(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GoalEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "Goal");
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(32).IsRequired();
            entity.Property(e => e.Target).HasPrecision(18, 2);
            entity.Property(e => e.Current).HasPrecision(18, 2);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureGoalMine(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GoalMineEntity>(entity =>
        {
            entity.ToTable("GoalMine");
            entity.HasKey(e => new { e.GoalId, e.MineId });
            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasIndex(e => new { e.UserId, e.IsDeleted });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Goal).WithMany(e => e.MineLinks).HasForeignKey(e => e.GoalId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Mine).WithMany(e => e.GoalLinks).HasForeignKey(e => e.MineId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureNotification(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "Notification");
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.Body).IsRequired();
            entity.Property(e => e.Type).HasMaxLength(32).IsRequired();
            entity.Property(e => e.DedupeKey).HasMaxLength(128).IsRequired();
            entity.HasIndex(e => new { e.UserId, e.DedupeKey }).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.ReadAt, e.DismissedAt });
        });
    }

    private static void ConfigureMineYieldHistory(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MineYieldHistoryEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "MineYieldHistory");
            entity.Property(e => e.RatePct).HasPrecision(5, 2);
            entity.Property(e => e.DeclaredAmount).HasPrecision(18, 2);
            entity.Property(e => e.BalanceAtTime).HasPrecision(18, 2);
            entity.Property(e => e.Notes).HasMaxLength(200);
            entity.HasIndex(e => new { e.MineId, e.EffectiveYear });
            entity.HasOne(e => e.Mine).WithMany(m => m.YieldHistories).HasForeignKey(e => e.MineId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureDividendReceipt(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DividendReceiptEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "DividendReceipt");
            entity.ToTable("DividendReceipt", table =>
            {
                table.HasCheckConstraint("CK_DividendReceipt_Shares", "\"SharesAtRecordDate\" > 0");
                table.HasCheckConstraint("CK_DividendReceipt_Amounts", "\"GrossAmount\" >= 0 AND \"TaxWithheldAmount\" >= 0 AND \"NetAmount\" >= 0 AND \"GrossAmount\" = \"TaxWithheldAmount\" + \"NetAmount\"");
            });
            entity.Property(e => e.SharesAtRecordDate).HasPrecision(20, 8);
            entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(e => e.GrossAmount).HasPrecision(18, 2);
            entity.Property(e => e.TaxWithheldAmount).HasPrecision(18, 2);
            entity.Property(e => e.NetAmount).HasPrecision(18, 2);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.HasIndex(e => new { e.UserId, e.StockId, e.PaymentDate });
            entity.HasOne<Stock>().WithMany().HasForeignKey(e => e.StockId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OMM.Shared.Models.Finance.DividendDistribution>().WithMany()
                .HasForeignKey(e => e.DividendDistributionId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureDividendReceiptComponent(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DividendReceiptComponentEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "DividendReceiptComponent");
            entity.ToTable("DividendReceiptComponent", table =>
            {
                table.HasCheckConstraint("CK_DividendReceiptComponent_Amounts", "\"GrossAmountPerShare\" >= 0 AND \"GrossAmount\" >= 0 AND \"TaxWithheldAmount\" >= 0 AND \"NetAmount\" >= 0 AND \"GrossAmount\" = \"TaxWithheldAmount\" + \"NetAmount\"");
                table.HasCheckConstraint("CK_DividendReceiptComponent_Rate", "\"AppliedRatePercent\" IS NULL OR (\"AppliedRatePercent\" >= 0 AND \"AppliedRatePercent\" <= 100)");
            });
            entity.Property(e => e.ComponentTypeCode).HasMaxLength(40).IsRequired();
            entity.Property(e => e.DisplayLabel).HasMaxLength(200).IsRequired();
            entity.Property(e => e.TaxCategoryCode).HasMaxLength(40).IsRequired();
            entity.Property(e => e.GrossAmountPerShare).HasPrecision(18, 6);
            entity.Property(e => e.GrossAmount).HasPrecision(18, 2);
            entity.Property(e => e.TaxWithheldAmount).HasPrecision(18, 2);
            entity.Property(e => e.NetAmount).HasPrecision(18, 2);
            entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(e => e.AppliedMethodCode).HasMaxLength(40);
            entity.Property(e => e.AppliedRatePercent).HasPrecision(9, 6);
            entity.Property(e => e.AppliedTaxRuleSnapshotJson).HasColumnType("jsonb");
            entity.HasIndex(e => new { e.UserId, e.DividendReceiptId, e.SortOrder });
            entity.HasOne(e => e.Receipt).WithMany(e => e.Components)
                .HasForeignKey(e => new { e.UserId, e.DividendReceiptId })
                .HasPrincipalKey(e => new { e.UserId, e.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<OMM.Shared.Models.Finance.DividendDistributionComponent>().WithMany()
                .HasForeignKey(e => e.DividendDistributionComponentId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<OMM.Shared.Models.Finance.DividendTaxTreatmentRule>().WithMany()
                .HasForeignKey(e => e.DividendTaxTreatmentRuleId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureStockTrade(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockTradeEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "StockTrade");
            entity.ToTable("StockTrade", table =>
            {
                table.HasCheckConstraint("CK_StockTrade_EntryType", "\"EntryType\" IN ('Buy','Sell','OpeningBalance')");
                table.HasCheckConstraint("CK_StockTrade_Status", "\"Status\" IN ('Active','Voided')");
                table.HasCheckConstraint("CK_StockTrade_FeeEntryMode", "\"FeeEntryMode\" IN ('Estimated','AdjustedLines','ManualTotal','None')");
                table.HasCheckConstraint("CK_StockTrade_Quantity", "\"Quantity\" > 0");
                table.HasCheckConstraint("CK_StockTrade_Amounts", "\"UnitPrice\" >= 0 AND \"GrossTradeAmount\" >= 0 AND \"TotalFeeAmount\" >= 0 AND \"NetTradeAmount\" >= 0");
                table.HasCheckConstraint("CK_StockTrade_FxRate", "\"AppliedFxRate\" IS NULL OR \"AppliedFxRate\" > 0");
                table.HasCheckConstraint("CK_StockTrade_FxSourceKind", "\"FxSourceKind\" IS NULL OR \"FxSourceKind\" IN ('SameCurrency','AdminReference','ManualOverride','ManualEntry','Unavailable')");
            });
            entity.Property(e => e.EntryType).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(e => e.Quantity).HasPrecision(20, 8);
            entity.Property(e => e.UnitPrice).HasPrecision(18, 6);
            entity.Property(e => e.NativeCurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(e => e.GrossTradeAmount).HasPrecision(18, 4);
            entity.Property(e => e.TotalFeeAmount).HasPrecision(18, 4);
            entity.Property(e => e.NetTradeAmount).HasPrecision(18, 4);
            entity.Property(e => e.FeeEntryMode).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(e => e.AppliedBrokerProfileCode).HasMaxLength(64);
            entity.Property(e => e.AppliedBrokerProfileName).HasMaxLength(150);
            entity.Property(e => e.FxTargetCurrencyCode).HasMaxLength(3);
            entity.Property(e => e.AppliedFxRate).HasPrecision(18, 8);
            entity.Property(e => e.FxSourceKind).HasConversion<string>().HasMaxLength(24);
            entity.Property(e => e.FxSourceReference).HasMaxLength(200);
            entity.Property(e => e.ConvertedNetAmount).HasPrecision(18, 4);
            entity.Property(e => e.VoidReason).HasMaxLength(300);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.HasIndex(e => new { e.UserId, e.Status, e.TradeDate });
            entity.HasIndex(e => new { e.UserId, e.StockId, e.TradeDate });
            entity.HasIndex(e => new { e.UserId, e.MineId, e.TradeDate });
            entity.HasOne(e => e.Mine).WithMany().HasForeignKey(e => e.MineId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Stock>().WithMany().HasForeignKey(e => e.StockId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockTradeEntity>().WithMany().HasForeignKey(e => e.ReplacesTradeId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureStockTradeFeeLine(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockTradeFeeLineEntity>(entity =>
        {
            ConfigureUserOwnedEntity(entity, "StockTradeFeeLine");
            entity.ToTable("StockTradeFeeLine", table =>
            {
                table.HasCheckConstraint("CK_StockTradeFeeLine_SourceKind", "\"SourceKind\" IN ('Estimated','Overridden','Manual')");
                table.HasCheckConstraint("CK_StockTradeFeeLine_Amounts", "\"Amount\" >= 0 AND (\"EstimatedAmount\" IS NULL OR \"EstimatedAmount\" >= 0)");
            });
            entity.Property(e => e.RuleCode).HasMaxLength(50);
            entity.Property(e => e.Label).HasMaxLength(200).IsRequired();
            entity.Property(e => e.BasisCode).HasMaxLength(32);
            entity.Property(e => e.RateOrAmountSnapshot).HasPrecision(18, 6);
            entity.Property(e => e.EstimatedAmount).HasPrecision(18, 4);
            entity.Property(e => e.Amount).HasPrecision(18, 4);
            entity.Property(e => e.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(e => e.SourceKind).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(e => e.CopiedRuleSnapshotJson).HasColumnType("jsonb");
            entity.HasIndex(e => new { e.UserId, e.StockTradeId, e.SortOrder });
            entity.HasOne(e => e.Trade).WithMany(e => e.FeeLines)
                .HasForeignKey(e => new { e.UserId, e.StockTradeId })
                .HasPrincipalKey(e => new { e.UserId, e.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureUserOwnedEntity<TEntity>(EntityTypeBuilder<TEntity> entity, string tableName)
        where TEntity : UserOwnedEntity
    {
        entity.ToTable(tableName);
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => new { e.UserId, e.Id }).IsUnique();
        entity.HasIndex(e => new { e.UserId, e.IsDeleted });
        entity.HasQueryFilter(e => !e.IsDeleted);
        entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
