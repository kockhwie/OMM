using Microsoft.EntityFrameworkCore;

namespace OMM.Shared.Models.MasterData;

public static class StockPriceObservationModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockPriceObservation>(entity =>
        {
            entity.ToTable("StockPriceObservation", "public");
            entity.HasKey(observation => observation.Id);
            entity.Property(observation => observation.PricePerShare).HasPrecision(18, 6);
            entity.Property(observation => observation.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(observation => observation.SourceReference).HasMaxLength(300).IsRequired();
            entity.Property(observation => observation.CreatedByUserId).HasColumnType("text");
            entity.Property(observation => observation.ModifiedByUserId).HasColumnType("text");
            entity.Property(observation => observation.DeletedByUserId).HasColumnType("text");
            entity.HasIndex(observation => new { observation.StockId, observation.AsOfDate });
            entity.HasIndex(observation => observation.CatalogImportBatchId);
            entity.HasOne<Stock>()
                .WithMany()
                .HasForeignKey(observation => observation.StockId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<StockCatalogImportBatch>()
                .WithMany()
                .HasForeignKey(observation => observation.CatalogImportBatchId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(observation => !observation.IsDeleted);
        });
    }
}
