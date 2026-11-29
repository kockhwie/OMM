using Microsoft.EntityFrameworkCore;
using OMM.Public.Data.Entities;
using OMM.Shared.CrystalBall;

namespace OMM.Public.Data;

public partial class ApplicationDbContext
{
    public DbSet<CrystalBallStockSectorMapping> CrystalBallStockSectorMappings => Set<CrystalBallStockSectorMapping>();
    public DbSet<CrystalBallAnalysis> CrystalBallAnalyses => Set<CrystalBallAnalysis>();
    public DbSet<CrystalBallScenario> CrystalBallScenarios => Set<CrystalBallScenario>();
    public DbSet<CrystalBallScenarioNode> CrystalBallScenarioNodes => Set<CrystalBallScenarioNode>();
    public DbSet<CrystalBallScenarioEdge> CrystalBallScenarioEdges => Set<CrystalBallScenarioEdge>();
    public DbSet<CrystalBallSectorImpact> CrystalBallSectorImpacts => Set<CrystalBallSectorImpact>();
    public DbSet<CrystalBallPortfolioImpact> CrystalBallPortfolioImpacts => Set<CrystalBallPortfolioImpact>();
    public DbSet<CrystalBallRecommendation> CrystalBallRecommendations => Set<CrystalBallRecommendation>();
    public DbSet<CrystalBallSource> CrystalBallSources => Set<CrystalBallSource>();
    public DbSet<CrystalBallAiAttempt> CrystalBallAiAttempts => Set<CrystalBallAiAttempt>();
    public DbSet<CrystalBallHistoricalEvent> CrystalBallHistoricalEvents => Set<CrystalBallHistoricalEvent>();
    public DbSet<CrystalBallHistoricalEventReference> CrystalBallHistoricalEventReferences => Set<CrystalBallHistoricalEventReference>();
    public DbSet<CrystalBallFeedback> CrystalBallFeedback => Set<CrystalBallFeedback>();
    public DbSet<CrystalBallAiIncident> CrystalBallAiIncidents => Set<CrystalBallAiIncident>();

    static partial void ConfigureCrystalBallData(ModelBuilder modelBuilder)
    {
        CrystalBallModelConfiguration.Configure(modelBuilder);

        modelBuilder.Entity<CrystalBallAnalysis>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.MemberId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<CrystalBallPortfolioImpact>()
            .HasOne<MinePositionEntity>()
            .WithMany()
            .HasForeignKey(e => e.HoldingId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
