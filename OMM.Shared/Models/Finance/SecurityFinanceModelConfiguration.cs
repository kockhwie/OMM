using Microsoft.EntityFrameworkCore;
using OMM.Shared.Models.MasterData;

namespace OMM.Shared.Models.Finance;

/// <summary>Shared table mappings used by both Public and Admin contexts.</summary>
public static class SecurityFinanceModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FxRateEntity>(entity =>
        {
            entity.ToTable("FxRate", "public", table =>
            {
                table.HasCheckConstraint("CK_FxRate_CurrencyPair", "\"FromCurrencyCode\" <> \"ToCurrencyCode\"");
                table.HasCheckConstraint("CK_FxRate_Rate", "\"Rate\" > 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FromCurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.ToCurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Rate).HasPrecision(18, 8);
            entity.Property(x => x.SourceReference).HasMaxLength(300).IsRequired();
            entity.Property(x => x.SourceUrl).HasMaxLength(1000);
            entity.Property(x => x.Notes).HasColumnType("text");
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(x => x.CreatedByUserId).HasColumnType("text");
            entity.Property(x => x.ModifiedByUserId).HasColumnType("text");
            entity.Property(x => x.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.FromCurrencyCode, x.ToCurrencyCode, x.RateDate }).IsUnique();
            entity.HasIndex(x => new { x.IsActive, x.FromCurrencyCode, x.ToCurrencyCode, x.RateDate });
        });

        modelBuilder.Entity<StockAlias>(entity =>
        {
            entity.ToTable("StockAlias", "public", table =>
                table.HasCheckConstraint("CK_StockAlias_Validity", "\"ValidTo\" IS NULL OR \"ValidFrom\" IS NULL OR \"ValidTo\" >= \"ValidFrom\""));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AliasText).HasMaxLength(200).IsRequired();
            entity.Property(x => x.AliasType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.LanguageCode).HasMaxLength(16);
            entity.Property(x => x.Source).HasMaxLength(300);
            entity.Property(x => x.CreatedByUserId).HasColumnType("text");
            entity.Property(x => x.ModifiedByUserId).HasColumnType("text");
            entity.Property(x => x.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.StockId, x.IsActive });
            entity.HasIndex(x => x.AliasText);
            entity.HasOne(x => x.Stock).WithMany(x => x.Aliases).HasForeignKey(x => x.StockId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DividendDistribution>(entity =>
        {
            entity.ToTable("DividendDistribution", "public", table =>
                table.HasCheckConstraint("CK_DividendDistribution_Status", "\"Status\" IN ('Draft','Confirmed','Cancelled')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.SourceName).HasMaxLength(200);
            entity.Property(x => x.SourceReference).HasMaxLength(300);
            entity.Property(x => x.SourceUrl).HasMaxLength(1000);
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(x => x.CreatedByUserId).HasColumnType("text");
            entity.Property(x => x.ModifiedByUserId).HasColumnType("text");
            entity.Property(x => x.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.StockId, x.ExDate });
            entity.HasOne<Stock>().WithMany().HasForeignKey(x => x.StockId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DividendDistributionComponent>(entity =>
        {
            entity.ToTable("DividendDistributionComponent", "public", table =>
                table.HasCheckConstraint("CK_DividendDistributionComponent_GrossAmount", "\"GrossAmountPerShare\" >= 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ComponentTypeCode).HasMaxLength(40).IsRequired();
            entity.Property(x => x.DisplayLabel).HasMaxLength(200).IsRequired();
            entity.Property(x => x.GrossAmountPerShare).HasPrecision(18, 6);
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.TaxCategoryCode).HasMaxLength(40).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(300);
            entity.HasQueryFilter(x => !x.DividendDistribution.IsDeleted);
            entity.HasIndex(x => new { x.DividendDistributionId, x.SortOrder });
            entity.HasOne(x => x.DividendDistribution).WithMany(x => x.Components)
                .HasForeignKey(x => x.DividendDistributionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DividendTaxTreatmentRule>(entity =>
        {
            entity.ToTable("DividendTaxTreatmentRule", "public", table =>
            {
                table.HasCheckConstraint("CK_DividendTaxTreatmentRule_Validity", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                table.HasCheckConstraint("CK_DividendTaxTreatmentRule_Rate", "\"RatePercent\" IS NULL OR (\"RatePercent\" >= 0 AND \"RatePercent\" <= 100)");
                table.HasCheckConstraint("CK_DividendTaxTreatmentRule_Threshold", "\"ThresholdAmount\" IS NULL OR \"ThresholdAmount\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.JurisdictionCode).HasMaxLength(8).IsRequired();
            entity.Property(x => x.TaxCategoryCode).HasMaxLength(40).IsRequired();
            entity.Property(x => x.HolderCategoryCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ResidencyCode).HasMaxLength(24).IsRequired();
            entity.Property(x => x.CalculationMethodCode).HasMaxLength(40).IsRequired();
            entity.Property(x => x.RatePercent).HasPrecision(9, 6);
            entity.Property(x => x.ThresholdAmount).HasPrecision(18, 4);
            entity.Property(x => x.ThresholdCurrencyCode).HasMaxLength(3);
            entity.Property(x => x.RuleParametersJson).HasColumnType("jsonb");
            entity.Property(x => x.SourceReference).HasMaxLength(300).IsRequired();
            entity.Property(x => x.SourceUrl).HasMaxLength(1000);
            entity.Property(x => x.Notes).HasColumnType("text");
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(x => x.CreatedByUserId).HasColumnType("text");
            entity.Property(x => x.ModifiedByUserId).HasColumnType("text");
            entity.Property(x => x.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.JurisdictionCode, x.TaxCategoryCode, x.HolderCategoryCode, x.ResidencyCode, x.EffectiveFrom }).IsUnique();
            entity.HasIndex(x => new { x.IsActive, x.EffectiveFrom, x.EffectiveTo });
        });

        modelBuilder.Entity<MarketTradeFeeRuleEntity>(entity =>
        {
            entity.ToTable("MarketTradeFeeRule", "public", table =>
            {
                table.HasCheckConstraint("CK_MarketTradeFeeRule_Validity", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                table.HasCheckConstraint("CK_MarketTradeFeeRule_Rate", "\"RateOrAmount\" >= 0");
                table.HasCheckConstraint("CK_MarketTradeFeeRule_Bounds", "(\"Minimum\" IS NULL OR \"Minimum\" >= 0) AND (\"Maximum\" IS NULL OR \"Maximum\" >= 0) AND (\"Minimum\" IS NULL OR \"Maximum\" IS NULL OR \"Minimum\" <= \"Maximum\")");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RuleCode).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Label).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.SecurityType).HasMaxLength(40);
            entity.Property(x => x.Basis).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.RateOrAmount).HasPrecision(18, 6);
            entity.Property(x => x.AppliesTo).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Minimum).HasPrecision(18, 4);
            entity.Property(x => x.Maximum).HasPrecision(18, 4);
            entity.Property(x => x.Rounding).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.DependsOnRuleCode).HasMaxLength(50);
            entity.Property(x => x.BlockSize).HasPrecision(18, 4);
            entity.Property(x => x.SourceReference).HasMaxLength(300).IsRequired();
            entity.Property(x => x.SourceUrl).HasMaxLength(1000);
            entity.Property(x => x.Notes).HasColumnType("text");
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(x => x.CreatedByUserId).HasColumnType("text");
            entity.Property(x => x.ModifiedByUserId).HasColumnType("text");
            entity.Property(x => x.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.IsActive, x.CurrencyCode, x.EffectiveFrom, x.EffectiveTo });
            entity.HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Exchange>().WithMany().HasForeignKey(x => x.ExchangeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Market>().WithMany().HasForeignKey(x => x.MarketId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BrokerFeePlanEntity>(entity =>
        {
            entity.ToTable("BrokerFeePlan", "public", table =>
            {
                table.HasCheckConstraint("CK_BrokerFeePlan_Validity", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ProfileCode).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(x => x.SourceReference).HasMaxLength(300);
            entity.Property(x => x.SourceUrl).HasMaxLength(1000);
            entity.Property(x => x.Notes).HasColumnType("text");
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(x => x.CreatedByUserId).HasColumnType("text");
            entity.Property(x => x.ModifiedByUserId).HasColumnType("text");
            entity.Property(x => x.DeletedByUserId).HasColumnType("text");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.ProfileCode, x.EffectiveFrom }).IsUnique();
            entity.HasIndex(x => new { x.IsActive, x.CurrencyCode, x.EffectiveFrom, x.EffectiveTo });
            entity.HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Exchange>().WithMany().HasForeignKey(x => x.ExchangeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Market>().WithMany().HasForeignKey(x => x.MarketId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BrokerFeePlanRuleEntity>(entity =>
        {
            entity.ToTable("BrokerFeePlanRule", "public", table =>
            {
                table.HasCheckConstraint("CK_BrokerFeePlanRule_Rate", "\"RateOrAmount\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RouteCode).HasMaxLength(50);
            entity.Property(x => x.RouteLabel).HasMaxLength(120);
            entity.Property(x => x.RuleCode).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Label).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Basis).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.RateOrAmount).HasPrecision(18, 6);
            entity.Property(x => x.AppliesTo).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Minimum).HasPrecision(18, 4);
            entity.Property(x => x.Maximum).HasPrecision(18, 4);
            entity.Property(x => x.Rounding).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.DependsOnRuleCode).HasMaxLength(50);
            entity.Property(x => x.BlockSize).HasPrecision(18, 4);
            entity.Property(x => x.MinTradeValue).HasPrecision(18, 4);
            entity.Property(x => x.MaxTradeValue).HasPrecision(18, 4);
            entity.Property(x => x.SecurityType).HasMaxLength(40);
            entity.Property(x => x.SourceReference).HasMaxLength(300);
            entity.HasQueryFilter(x => !x.BrokerFeePlan.IsDeleted);
            entity.HasIndex(x => new { x.BrokerFeePlanId, x.SortOrder });
            entity.HasOne(x => x.BrokerFeePlan).WithMany(x => x.PlanRules)
                .HasForeignKey(x => x.BrokerFeePlanId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BrokerFeePlanMarketOverrideEntity>(entity =>
        {
            entity.ToTable("BrokerFeePlanMarketOverride", "public");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MarketRuleCode).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Treatment).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.CustomLabel).HasMaxLength(200);
            entity.Property(x => x.CustomBasis).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.CustomRateOrAmount).HasPrecision(18, 6);
            entity.Property(x => x.CustomAppliesTo).HasConversion<string>().HasMaxLength(16);
            entity.Property(x => x.CustomMinimum).HasPrecision(18, 4);
            entity.Property(x => x.CustomMaximum).HasPrecision(18, 4);
            entity.Property(x => x.CustomRounding).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.CustomDependsOnRuleCode).HasMaxLength(50);
            entity.Property(x => x.CustomBlockSize).HasPrecision(18, 4);
            entity.Property(x => x.Explanation).HasMaxLength(300);
            entity.HasQueryFilter(x => !x.BrokerFeePlan.IsDeleted);
            entity.HasIndex(x => new { x.BrokerFeePlanId, x.MarketRuleCode }).IsUnique();
            entity.HasOne(x => x.BrokerFeePlan).WithMany(x => x.MarketChargeOverrides)
                .HasForeignKey(x => x.BrokerFeePlanId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
