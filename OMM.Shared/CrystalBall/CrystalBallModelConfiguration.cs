using Microsoft.EntityFrameworkCore;
using OMM.Shared.Models.MasterData;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Shared EF Core model configuration for all Crystal Ball v2.6 tables in the <c>public</c> schema.
/// </summary>
public static class CrystalBallModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        ConfigureStockSectorMappings(modelBuilder);

        modelBuilder.Entity<CrystalBallAnalysis>(entity =>
        {
            entity.ToTable("crystal_ball_analyses", "public");
            entity.HasKey(e => e.AnalysisId);
            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.MemberId).HasColumnName("member_id").HasMaxLength(450).IsRequired();
            entity.Property(e => e.QuestionText).HasColumnName("question_text").HasColumnType("text").IsRequired();
            entity.Property(e => e.NormalizedQuestion).HasColumnName("normalized_question").HasColumnType("text");
            entity.Property(e => e.NormalizedScenarioKey).HasColumnName("normalized_scenario_key").HasMaxLength(120);
            entity.Property(e => e.PrimaryIntent).HasColumnName("primary_intent").HasMaxLength(50).IsRequired();
            entity.Property(e => e.SecondaryIntentsJson).HasColumnName("secondary_intents").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
            entity.Property(e => e.ClaimStatus).HasColumnName("claim_status").HasMaxLength(30).HasDefaultValue("NOT_CHECKED").IsRequired();
            entity.Property(e => e.TimeFramingJson).HasColumnName("time_framing").HasColumnType("jsonb").HasDefaultValue("{}").IsRequired();
            entity.Property(e => e.AnalysisBadgesJson).HasColumnName("analysis_badges").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
            entity.Property(e => e.FinancialRelevance).HasColumnName("financial_relevance").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(e => e.StageStatesJson).HasColumnName("stage_states").HasColumnType("jsonb").HasDefaultValue("{}").IsRequired();
            entity.Property(e => e.Language).HasColumnName("language").HasMaxLength(10).HasDefaultValue("en").IsRequired();
            entity.Property(e => e.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(80).IsRequired();
            entity.Property(e => e.ParentAnalysisId).HasColumnName("parent_analysis_id");
            entity.Property(e => e.PortfolioAnalysisOptIn).HasColumnName("portfolio_analysis_opt_in").HasDefaultValue(false);
            entity.Property(e => e.MemberAiProcessingConsent).HasColumnName("member_ai_processing_consent").HasDefaultValue(false);
            entity.Property(e => e.SectorTaxonomyVersion).HasColumnName("sector_taxonomy_version").HasMaxLength(40);
            entity.Property(e => e.PortfolioSnapshotId).HasColumnName("portfolio_snapshot_id");
            entity.Property(e => e.PortfolioSnapshotVersion).HasColumnName("portfolio_snapshot_version").HasMaxLength(40);
            entity.Property(e => e.PortfolioSnapshotCapturedAt).HasColumnName("portfolio_snapshot_captured_at");
            entity.Property(e => e.DenominatorBasis).HasColumnName("denominator_basis").HasMaxLength(40);
            entity.Property(e => e.PromptVersion).HasColumnName("prompt_version").HasMaxLength(100).IsRequired();
            entity.Property(e => e.SchemaVersion).HasColumnName("schema_version").HasMaxLength(40).IsRequired();
            entity.Property(e => e.ModelUsed).HasColumnName("model_used").HasMaxLength(100);
            entity.Property(e => e.ProviderUsed).HasColumnName("provider_used").HasMaxLength(50);
            entity.Property(e => e.FallbackUsed).HasColumnName("fallback_used").HasDefaultValue(false);
            entity.Property(e => e.InputTokens).HasColumnName("input_tokens").HasDefaultValue(0);
            entity.Property(e => e.OutputTokens).HasColumnName("output_tokens").HasDefaultValue(0);
            entity.Property(e => e.EstimatedCost).HasColumnName("estimated_cost").HasPrecision(12, 6).HasDefaultValue(0m);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");

            entity.HasIndex(e => new { e.MemberId, e.IdempotencyKey }).IsUnique().HasDatabaseName("ux_cb_analyses_idempotency");
            entity.HasIndex(e => new { e.MemberId, e.CreatedAt }).HasDatabaseName("idx_cb_analyses_member_created");
            entity.HasIndex(e => e.Status).HasDatabaseName("idx_cb_analyses_status");
            entity.HasIndex(e => e.ParentAnalysisId).HasDatabaseName("idx_cb_analyses_parent");
        });

        modelBuilder.Entity<CrystalBallScenario>(entity =>
        {
            entity.ToTable("crystal_ball_scenarios", "public");
            entity.HasKey(e => e.ScenarioId);
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id");
            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.ScenarioTitle).HasColumnName("scenario_title").HasColumnType("text").IsRequired();
            entity.Property(e => e.ScenarioFamily).HasColumnName("scenario_family").HasMaxLength(80);
            entity.Property(e => e.ScenarioVariant).HasColumnName("scenario_variant").HasMaxLength(120);
            entity.Property(e => e.ScenarioLabel).HasColumnName("scenario_label").HasColumnType("text");
            entity.Property(e => e.ScenarioType).HasColumnName("scenario_type").HasMaxLength(80);
            entity.Property(e => e.ScenarioTypeConfidence).HasColumnName("scenario_type_confidence").HasPrecision(4, 3);
            entity.Property(e => e.ScenarioTypeSource).HasColumnName("scenario_type_source").HasMaxLength(30);
            entity.Property(e => e.SectorTaxonomyVersion).HasColumnName("sector_taxonomy_version").HasMaxLength(40).IsRequired();
            entity.Property(e => e.BaseCase).HasColumnName("base_case").HasColumnType("text").IsRequired();
            entity.Property(e => e.UpsideCase).HasColumnName("upside_case").HasColumnType("text");
            entity.Property(e => e.DownsideCase).HasColumnName("downside_case").HasColumnType("text");
            entity.Property(e => e.UnverifiedClaimPathsJson).HasColumnName("unverified_claim_paths").HasColumnType("jsonb").HasDefaultValue("{}").IsRequired();
            entity.Property(e => e.MonitoringPlanJson).HasColumnName("monitoring_plan").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
            entity.Property(e => e.Disclaimer).HasColumnName("disclaimer").HasColumnType("text");
            entity.Property(e => e.TimeHorizon).HasColumnName("time_horizon").HasMaxLength(20).IsRequired();
            entity.Property(e => e.OverallMarketImpact).HasColumnName("overall_market_impact").HasMaxLength(30).IsRequired();
            entity.Property(e => e.AnalysisConfidence).HasColumnName("analysis_confidence").HasMaxLength(20).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.Analysis).WithMany(a => a.Scenarios).HasForeignKey(e => e.AnalysisId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CrystalBallScenarioNode>(entity =>
        {
            entity.ToTable("crystal_ball_scenario_nodes", "public");
            entity.HasKey(e => e.NodeId);
            entity.Property(e => e.NodeId).HasColumnName("node_id");
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id");
            entity.Property(e => e.NodeType).HasColumnName("node_type").HasMaxLength(30).IsRequired();
            entity.Property(e => e.Label).HasColumnName("label").HasColumnType("text").IsRequired();
            entity.Property(e => e.OmmSectorId).HasColumnName("omm_sector_id");
            entity.Property(e => e.OmmSubsectorId).HasColumnName("omm_subsector_id");
            entity.Property(e => e.Ticker).HasColumnName("ticker").HasMaxLength(30);
            entity.Property(e => e.CommodityCode).HasColumnName("commodity_code").HasMaxLength(50);
            entity.Property(e => e.CountryCode).HasColumnName("country_code").HasMaxLength(10);
            entity.Property(e => e.CurrencyCode).HasColumnName("currency_code").HasMaxLength(10);

            entity.HasOne(e => e.Scenario).WithMany(s => s.Nodes).HasForeignKey(e => e.ScenarioId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Sector>().WithMany().HasForeignKey(e => e.OmmSectorId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SubSector>().WithMany().HasForeignKey(e => e.OmmSubsectorId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(e => e.ScenarioId).HasDatabaseName("idx_cb_scenario_nodes_scenario");
            entity.HasIndex(e => e.OmmSectorId).HasDatabaseName("idx_cb_scenario_nodes_sector");
            entity.HasIndex(e => e.OmmSubsectorId).HasDatabaseName("idx_cb_scenario_nodes_subsector");
        });

        modelBuilder.Entity<CrystalBallScenarioEdge>(entity =>
        {
            entity.ToTable("crystal_ball_scenario_edges", "public");
            entity.HasKey(e => e.EdgeId);
            entity.Property(e => e.EdgeId).HasColumnName("edge_id");
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id");
            entity.Property(e => e.FromNodeId).HasColumnName("from_node_id");
            entity.Property(e => e.ToNodeId).HasColumnName("to_node_id");
            entity.Property(e => e.Relationship).HasColumnName("relationship").HasMaxLength(50).IsRequired();
            entity.Property(e => e.ImpactDirection).HasColumnName("impact_direction").HasMaxLength(30).IsRequired();
            entity.Property(e => e.ImpactStrength).HasColumnName("impact_strength").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Rationale).HasColumnName("rationale").HasColumnType("text").IsRequired();

            entity.HasOne(e => e.Scenario).WithMany(s => s.Edges).HasForeignKey(e => e.ScenarioId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<CrystalBallScenarioNode>().WithMany().HasForeignKey(e => e.FromNodeId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<CrystalBallScenarioNode>().WithMany().HasForeignKey(e => e.ToNodeId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(e => e.ScenarioId).HasDatabaseName("idx_cb_scenario_edges_scenario");
            entity.HasIndex(e => e.FromNodeId).HasDatabaseName("idx_cb_scenario_edges_from_node");
            entity.HasIndex(e => e.ToNodeId).HasDatabaseName("idx_cb_scenario_edges_to_node");
        });

        modelBuilder.Entity<CrystalBallSectorImpact>(entity =>
        {
            entity.ToTable("crystal_ball_sector_impacts", "public");
            entity.HasKey(e => e.ImpactId);
            entity.Property(e => e.ImpactId).HasColumnName("impact_id");
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id");
            entity.Property(e => e.OmmSectorId).HasColumnName("omm_sector_id");
            entity.Ignore(e => e.SectorNameEn);
            entity.Property(e => e.OmmSubsectorId).HasColumnName("omm_subsector_id");
            entity.Property(e => e.SubsectorCode).HasColumnName("subsector_code").HasMaxLength(50);
            entity.Property(e => e.ImpactDirection).HasColumnName("impact_direction").HasMaxLength(30).IsRequired();
            entity.Property(e => e.ImpactStrength).HasColumnName("impact_strength").HasMaxLength(20).IsRequired();
            entity.Property(e => e.OpportunityOrRisk).HasColumnName("opportunity_or_risk").HasMaxLength(30).IsRequired();
            entity.Property(e => e.TimeHorizon).HasColumnName("time_horizon").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Rationale).HasColumnName("rationale").HasColumnType("text").IsRequired();
            entity.Property(e => e.Confidence).HasColumnName("confidence").HasMaxLength(20).IsRequired();
            entity.Property(e => e.MonitoringTriggersJson).HasColumnName("monitoring_triggers").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();

            entity.HasOne(e => e.Scenario).WithMany(s => s.SectorImpacts).HasForeignKey(e => e.ScenarioId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Sector>().WithMany().HasForeignKey(e => e.OmmSectorId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SubSector>().WithMany().HasForeignKey(e => e.OmmSubsectorId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(e => e.ScenarioId).HasDatabaseName("idx_cb_sector_impacts_scenario");
            entity.HasIndex(e => e.OmmSectorId).HasDatabaseName("idx_cb_sector_impacts_sector");
            entity.HasIndex(e => e.OmmSubsectorId).HasDatabaseName("idx_cb_sector_impacts_subsector");
        });

        modelBuilder.Entity<CrystalBallPortfolioImpact>(entity =>
        {
            entity.ToTable("crystal_ball_portfolio_impacts", "public");
            entity.HasKey(e => e.ImpactId);
            entity.Property(e => e.ImpactId).HasColumnName("impact_id");
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id");
            entity.Property(e => e.HoldingId).HasColumnName("holding_id");
            entity.Property(e => e.AssetIdentifierType).HasColumnName("asset_identifier_type").HasMaxLength(30).IsRequired();
            entity.Property(e => e.AssetIdentifier).HasColumnName("asset_identifier").HasMaxLength(80);
            entity.Property(e => e.HoldingName).HasColumnName("holding_name").HasColumnType("text");
            entity.Property(e => e.AssetType).HasColumnName("asset_type").HasMaxLength(50).IsRequired();
            entity.Property(e => e.OmmSectorId).HasColumnName("omm_sector_id");
            entity.Ignore(e => e.SectorNameEn);
            entity.Property(e => e.OmmSubsectorId).HasColumnName("omm_subsector_id");
            entity.Property(e => e.SubsectorCode).HasColumnName("subsector_code").HasMaxLength(50);
            entity.Property(e => e.PortfolioWeight).HasColumnName("portfolio_weight").HasPrecision(8, 4);
            entity.Property(e => e.ScenarioSensitivity).HasColumnName("scenario_sensitivity").HasMaxLength(20);
            entity.Property(e => e.ExposurePriorityScore).HasColumnName("exposure_priority_score").HasPrecision(8, 4);
            entity.Property(e => e.ImpactDirection).HasColumnName("impact_direction").HasMaxLength(30).IsRequired();
            entity.Property(e => e.OpportunityOrRisk).HasColumnName("opportunity_or_risk").HasMaxLength(30).IsRequired();
            entity.Property(e => e.Rationale).HasColumnName("rationale").HasColumnType("text");
            entity.Property(e => e.MonitoringTriggersJson).HasColumnName("monitoring_triggers").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
            entity.Property(e => e.DataCompleteness).HasColumnName("data_completeness").HasMaxLength(30).IsRequired();

            entity.HasOne(e => e.Scenario).WithMany(s => s.PortfolioImpacts).HasForeignKey(e => e.ScenarioId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Sector>().WithMany().HasForeignKey(e => e.OmmSectorId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SubSector>().WithMany().HasForeignKey(e => e.OmmSubsectorId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(e => e.ScenarioId).HasDatabaseName("idx_cb_portfolio_impacts_scenario");
            entity.HasIndex(e => e.HoldingId).HasDatabaseName("idx_cb_portfolio_impacts_holding");
            entity.HasIndex(e => e.OmmSubsectorId).HasDatabaseName("idx_cb_portfolio_impacts_subsector");
        });

        modelBuilder.Entity<CrystalBallRecommendation>(entity =>
        {
            entity.ToTable("crystal_ball_recommendations", "public");
            entity.HasKey(e => e.RecommendationId);
            entity.Property(e => e.RecommendationId).HasColumnName("recommendation_id");
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id");
            entity.Property(e => e.RecommendationAction).HasColumnName("recommendation_action").HasMaxLength(40).IsRequired();
            entity.Property(e => e.Confidence).HasColumnName("confidence").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Rationale).HasColumnName("rationale").HasColumnType("text").IsRequired();
            entity.Property(e => e.SuggestedAction).HasColumnName("suggested_action").HasColumnType("text").IsRequired();
            entity.Property(e => e.ConditionsJson).HasColumnName("conditions").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
            entity.Property(e => e.SuitabilityStatus).HasColumnName("suitability_status").HasMaxLength(30).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.Scenario).WithMany(s => s.Recommendations).HasForeignKey(e => e.ScenarioId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CrystalBallSource>(entity =>
        {
            entity.ToTable("crystal_ball_sources", "public");
            entity.HasKey(e => e.SourceId);
            entity.Property(e => e.SourceId).HasColumnName("source_id");
            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.SourceType).HasColumnName("source_type").HasMaxLength(30).IsRequired();
            entity.Property(e => e.Title).HasColumnName("title").HasColumnType("text");
            entity.Property(e => e.Publisher).HasColumnName("publisher").HasColumnType("text");
            entity.Property(e => e.Url).HasColumnName("url").HasColumnType("text");
            entity.Property(e => e.PublishedAt).HasColumnName("published_at");
            entity.Property(e => e.RetrievedAt).HasColumnName("retrieved_at");
            entity.Property(e => e.Reliability).HasColumnName("reliability").HasMaxLength(30);
            entity.Property(e => e.UsedFor).HasColumnName("used_for").HasColumnType("text");

            entity.HasOne(e => e.Analysis).WithMany(a => a.Sources).HasForeignKey(e => e.AnalysisId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CrystalBallAiAttempt>(entity =>
        {
            entity.ToTable("crystal_ball_ai_attempts", "public");
            entity.HasKey(e => e.AttemptId);
            entity.Property(e => e.AttemptId).HasColumnName("attempt_id");
            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.AiPurpose).HasColumnName("ai_purpose").HasMaxLength(50).IsRequired();
            entity.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(50).IsRequired();
            entity.Property(e => e.Model).HasColumnName("model").HasMaxLength(100).IsRequired();
            entity.Property(e => e.AttemptNumber).HasColumnName("attempt_number");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(30).IsRequired();
            entity.Property(e => e.ErrorCode).HasColumnName("error_code").HasMaxLength(60);
            entity.Property(e => e.ErrorMessage).HasColumnName("error_message").HasColumnType("text");
            entity.Property(e => e.LatencyMs).HasColumnName("latency_ms");
            entity.Property(e => e.InputTokens).HasColumnName("input_tokens").HasDefaultValue(0);
            entity.Property(e => e.OutputTokens).HasColumnName("output_tokens").HasDefaultValue(0);
            entity.Property(e => e.EstimatedCost).HasColumnName("estimated_cost").HasPrecision(12, 6).HasDefaultValue(0m);
            entity.Property(e => e.PromptVersion).HasColumnName("prompt_version").HasMaxLength(30).IsRequired();
            entity.Property(e => e.SchemaVersion).HasColumnName("schema_version").HasMaxLength(30).IsRequired();
            entity.Property(e => e.Retryable).HasColumnName("retryable");
            entity.Property(e => e.FallbackUsed).HasColumnName("fallback_used").HasDefaultValue(false);
            entity.Property(e => e.OccurredAt).HasColumnName("occurred_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.Analysis).WithMany(a => a.AiAttempts).HasForeignKey(e => e.AnalysisId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CrystalBallHistoricalEvent>(entity =>
        {
            entity.ToTable("crystal_ball_historical_events", "public");
            entity.HasKey(e => e.HistoricalEventId);
            entity.Property(e => e.HistoricalEventId).HasColumnName("historical_event_id");
            entity.Property(e => e.ReferenceKey).HasColumnName("reference_key").HasMaxLength(80).IsRequired();
            entity.Property(e => e.EventName).HasColumnName("event_name").HasColumnType("text").IsRequired();
            entity.Property(e => e.EventStartDate).HasColumnName("event_start_date");
            entity.Property(e => e.EventEndDate).HasColumnName("event_end_date");
            entity.Property(e => e.EventType).HasColumnName("event_type").HasMaxLength(60);
            entity.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasIndex(e => e.ReferenceKey).IsUnique();
        });

        modelBuilder.Entity<CrystalBallHistoricalEventReference>(entity =>
        {
            entity.ToTable("crystal_ball_historical_event_references", "public");
            entity.HasKey(e => e.ReferenceId);
            entity.Property(e => e.ReferenceId).HasColumnName("reference_id");
            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.HistoricalEventId).HasColumnName("historical_event_id");
            entity.Property(e => e.ReferenceKey).HasColumnName("reference_key").HasMaxLength(80).IsRequired();
            entity.Property(e => e.EventName).HasColumnName("event_name").HasColumnType("text").IsRequired();
            entity.Property(e => e.EventType).HasColumnName("event_type").HasMaxLength(60);
            entity.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
            entity.Property(e => e.IsVerified).HasColumnName("is_verified").IsRequired();

            entity.HasOne(e => e.Analysis).WithMany(a => a.HistoricalEventReferences)
                .HasForeignKey(e => e.AnalysisId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<CrystalBallHistoricalEvent>().WithMany()
                .HasForeignKey(e => e.HistoricalEventId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(e => e.AnalysisId).HasDatabaseName("idx_cb_historical_event_references_analysis");
        });

        modelBuilder.Entity<CrystalBallFeedback>(entity =>
        {
            entity.ToTable("crystal_ball_feedback", "public", table =>
            {
                table.HasCheckConstraint("CK_crystal_ball_feedback_rating", "rating BETWEEN 1 AND 5");
            });
            entity.HasKey(e => e.FeedbackId);
            entity.Property(e => e.FeedbackId).HasColumnName("feedback_id");
            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.Rating).HasColumnName("rating").IsRequired();
            entity.Property(e => e.Comment).HasColumnName("comment").HasMaxLength(2000);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.Analysis).WithMany(a => a.Feedback)
                .HasForeignKey(e => e.AnalysisId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => e.AnalysisId).IsUnique().HasDatabaseName("ux_cb_feedback_analysis");
        });

        modelBuilder.Entity<CrystalBallAiIncident>(entity =>
        {
            entity.ToTable("crystal_ball_ai_incidents", "public");
            entity.HasKey(e => e.IncidentId);
            entity.Property(e => e.IncidentId).HasColumnName("incident_id");
            entity.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(50).IsRequired();
            entity.Property(e => e.Model).HasColumnName("model").HasMaxLength(100);
            entity.Property(e => e.Severity).HasColumnName("severity").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Summary).HasColumnName("summary").HasColumnType("text").IsRequired();
            entity.Property(e => e.OpenedAt).HasColumnName("opened_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.ResolvedAt).HasColumnName("resolved_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id").HasColumnType("text");
            entity.Property(e => e.ResolvedByUserId).HasColumnName("resolved_by_user_id").HasColumnType("text");
            entity.Property(e => e.ResolutionNotes).HasColumnName("resolution_notes").HasColumnType("text");
            entity.HasIndex(e => new { e.ResolvedAt, e.OpenedAt }).HasDatabaseName("idx_cb_ai_incidents_status_opened");
            entity.HasIndex(e => new { e.Provider, e.Model, e.OpenedAt }).HasDatabaseName("idx_cb_ai_incidents_provider_model_opened");
        });
    }

    public static void ConfigureStockSectorMappings(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CrystalBallStockSectorMapping>(entity =>
        {
            entity.ToTable("crystal_ball_stock_sector_mappings", "public", table =>
            {
                table.HasCheckConstraint(
                    "ck_cb_stock_sector_mappings_relevance_score",
                    "\"relevance_score\" >= 0 AND \"relevance_score\" <= 1");
            });
            entity.HasKey(e => e.MappingId);
            entity.Property(e => e.MappingId).HasColumnName("mapping_id");
            entity.Property(e => e.StockId).HasColumnName("stock_id");
            entity.Property(e => e.ScenarioTheme).HasColumnName("scenario_theme").HasMaxLength(100).IsRequired();
            entity.Property(e => e.SectorId).HasColumnName("sector_id");
            entity.Property(e => e.SubSectorId).HasColumnName("subsector_id");
            entity.Property(e => e.RelevanceScore).HasColumnName("relevance_score").HasPrecision(4, 3);
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id").HasColumnType("text");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.ModifiedByUserId).HasColumnName("modified_by_user_id").HasColumnType("text");
            entity.Property(e => e.ModifiedAt).HasColumnName("modified_at");
            entity.Property(e => e.DeletedByUserId).HasColumnName("deleted_by_user_id").HasColumnType("text");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.Property(e => e.IsDeleted).HasColumnName("is_deleted").HasDefaultValue(false);

            entity.HasQueryFilter(e => !e.IsDeleted);
            entity.HasOne(e => e.Stock).WithMany().HasForeignKey(e => e.StockId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Sector).WithMany().HasForeignKey(e => e.SectorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.SubSector).WithMany().HasForeignKey(e => e.SubSectorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => new { e.StockId, e.ScenarioTheme })
                .IsUnique()
                .HasFilter("\"is_deleted\" = FALSE")
                .HasDatabaseName("ux_cb_stock_sector_mappings_stock_theme");
            entity.HasIndex(e => new { e.IsActive, e.StockId })
                .HasDatabaseName("idx_cb_stock_sector_mappings_active_stock");
        });
    }
}
