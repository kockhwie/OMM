using Microsoft.EntityFrameworkCore;

namespace OMM.Shared.Models.MasterData;

public static class StockCatalogImportModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockCatalogImportBatch>(entity =>
        {
            entity.ToTable("StockCatalogImportBatch", "public");
            entity.HasKey(batch => batch.Id);
            entity.Property(batch => batch.FileName).HasMaxLength(255).IsRequired();
            entity.Property(batch => batch.FileSha256).HasMaxLength(64).IsRequired();
            entity.Property(batch => batch.SourceReference).HasMaxLength(300).IsRequired();
            entity.Property(batch => batch.Mode).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(batch => batch.ReversedByUserId).HasColumnType("text");
            entity.Property(batch => batch.ReversalNote).HasMaxLength(500);
            entity.Property(batch => batch.CreatedByUserId).HasColumnType("text");
            entity.Property(batch => batch.ModifiedByUserId).HasColumnType("text");
            entity.Property(batch => batch.DeletedByUserId).HasColumnType("text");
            entity.HasIndex(batch => batch.CreatedAt);
            entity.HasIndex(batch => batch.FileSha256);
            entity.HasOne<Market>()
                .WithMany()
                .HasForeignKey(batch => batch.ReconcileMarketId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasMany(batch => batch.Changes)
                .WithOne(change => change.Batch)
                .HasForeignKey(change => change.BatchId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(batch => !batch.IsDeleted);
        });

        modelBuilder.Entity<StockCatalogImportChange>(entity =>
        {
            entity.ToTable("StockCatalogImportChange", "public");
            entity.HasKey(change => change.Id);
            entity.Property(change => change.Action).HasMaxLength(32).IsRequired();
            entity.Property(change => change.BeforeSnapshotJson).HasColumnType("jsonb");
            entity.Property(change => change.AfterSnapshotJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(change => change.StockId);
            entity.HasOne(change => change.Stock)
                .WithMany()
                .HasForeignKey(change => change.StockId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(change => !change.Batch.IsDeleted);
        });
    }
}
