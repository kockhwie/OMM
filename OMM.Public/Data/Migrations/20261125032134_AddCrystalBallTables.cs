using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalBallTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crystal_ball_analyses",
                schema: "public",
                columns: table => new
                {
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    question_text = table.Column<string>(type: "text", nullable: false),
                    normalized_question = table.Column<string>(type: "text", nullable: true),
                    normalized_scenario_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    primary_intent = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    secondary_intents = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    claim_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "NOT_CHECKED"),
                    time_framing = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                    analysis_badges = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    financial_relevance = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    stage_states = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                    language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "en"),
                    idempotency_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    parent_analysis_id = table.Column<Guid>(type: "uuid", nullable: true),
                    portfolio_analysis_opt_in = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    member_ai_processing_consent = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    sector_taxonomy_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    portfolio_snapshot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    denominator_basis = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    prompt_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    schema_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model_used = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    provider_used = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    fallback_used = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    input_tokens = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    output_tokens = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    estimated_cost = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false, defaultValue: 0m),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_analyses", x => x.analysis_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_analyses_AspNetUsers_member_id",
                        column: x => x.member_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_historical_events",
                schema: "public",
                columns: table => new
                {
                    historical_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    event_name = table.Column<string>(type: "text", nullable: false),
                    event_start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    event_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    event_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_historical_events", x => x.historical_event_id);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_ai_attempts",
                schema: "public",
                columns: table => new
                {
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ai_purpose = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    attempt_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    error_code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    latency_ms = table.Column<int>(type: "integer", nullable: true),
                    input_tokens = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    output_tokens = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    estimated_cost = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false, defaultValue: 0m),
                    prompt_version = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    schema_version = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    retryable = table.Column<bool>(type: "boolean", nullable: false),
                    fallback_used = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_ai_attempts", x => x.attempt_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_ai_attempts_crystal_ball_analyses_analysis_id",
                        column: x => x.analysis_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_analyses",
                        principalColumn: "analysis_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_scenarios",
                schema: "public",
                columns: table => new
                {
                    scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_title = table.Column<string>(type: "text", nullable: false),
                    scenario_family = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    scenario_variant = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    scenario_label = table.Column<string>(type: "text", nullable: true),
                    scenario_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    scenario_type_confidence = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: true),
                    scenario_type_source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    sector_taxonomy_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    base_case = table.Column<string>(type: "text", nullable: false),
                    upside_case = table.Column<string>(type: "text", nullable: true),
                    downside_case = table.Column<string>(type: "text", nullable: true),
                    time_horizon = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    overall_market_impact = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    analysis_confidence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_scenarios", x => x.scenario_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenarios_crystal_ball_analyses_analysis_id",
                        column: x => x.analysis_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_analyses",
                        principalColumn: "analysis_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_sources",
                schema: "public",
                columns: table => new
                {
                    source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    title = table.Column<string>(type: "text", nullable: true),
                    publisher = table.Column<string>(type: "text", nullable: true),
                    url = table.Column<string>(type: "text", nullable: true),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    retrieved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reliability = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    used_for = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_sources", x => x.source_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_sources_crystal_ball_analyses_analysis_id",
                        column: x => x.analysis_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_analyses",
                        principalColumn: "analysis_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_portfolio_impacts",
                schema: "public",
                columns: table => new
                {
                    impact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    holding_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asset_identifier_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    asset_identifier = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    holding_name = table.Column<string>(type: "text", nullable: true),
                    asset_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    omm_sector_id = table.Column<int>(type: "integer", nullable: true),
                    omm_subsector_id = table.Column<int>(type: "integer", nullable: true),
                    subsector_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    portfolio_weight = table.Column<decimal>(type: "numeric(8,4)", precision: 8, scale: 4, nullable: true),
                    scenario_sensitivity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    exposure_priority_score = table.Column<decimal>(type: "numeric(8,4)", precision: 8, scale: 4, nullable: true),
                    impact_direction = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    opportunity_or_risk = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rationale = table.Column<string>(type: "text", nullable: true),
                    monitoring_triggers = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    data_completeness = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_portfolio_impacts", x => x.impact_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_portfolio_impacts_MinePosition_holding_id",
                        column: x => x.holding_id,
                        principalTable: "MinePosition",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_crystal_ball_portfolio_impacts_Sector_omm_sector_id",
                        column: x => x.omm_sector_id,
                        principalTable: "Sector",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_portfolio_impacts_SubSector_omm_subsector_id",
                        column: x => x.omm_subsector_id,
                        principalTable: "SubSector",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_portfolio_impacts_crystal_ball_scenarios_scena~",
                        column: x => x.scenario_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenarios",
                        principalColumn: "scenario_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_recommendations",
                schema: "public",
                columns: table => new
                {
                    recommendation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recommendation_action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    confidence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rationale = table.Column<string>(type: "text", nullable: false),
                    suggested_action = table.Column<string>(type: "text", nullable: false),
                    conditions = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    suitability_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_recommendations", x => x.recommendation_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_recommendations_crystal_ball_scenarios_scenari~",
                        column: x => x.scenario_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenarios",
                        principalColumn: "scenario_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_scenario_nodes",
                schema: "public",
                columns: table => new
                {
                    node_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    node_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    label = table.Column<string>(type: "text", nullable: false),
                    omm_sector_id = table.Column<int>(type: "integer", nullable: true),
                    omm_subsector_id = table.Column<int>(type: "integer", nullable: true),
                    ticker = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    commodity_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    country_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    currency_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_scenario_nodes", x => x.node_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenario_nodes_Sector_omm_sector_id",
                        column: x => x.omm_sector_id,
                        principalTable: "Sector",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenario_nodes_SubSector_omm_subsector_id",
                        column: x => x.omm_subsector_id,
                        principalTable: "SubSector",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenario_nodes_crystal_ball_scenarios_scenario~",
                        column: x => x.scenario_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenarios",
                        principalColumn: "scenario_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_sector_impacts",
                schema: "public",
                columns: table => new
                {
                    impact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    omm_sector_id = table.Column<int>(type: "integer", nullable: false),
                    omm_subsector_id = table.Column<int>(type: "integer", nullable: true),
                    subsector_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    impact_direction = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    impact_strength = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    opportunity_or_risk = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    time_horizon = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rationale = table.Column<string>(type: "text", nullable: false),
                    confidence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monitoring_triggers = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_sector_impacts", x => x.impact_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_sector_impacts_Sector_omm_sector_id",
                        column: x => x.omm_sector_id,
                        principalTable: "Sector",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_sector_impacts_SubSector_omm_subsector_id",
                        column: x => x.omm_subsector_id,
                        principalTable: "SubSector",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_sector_impacts_crystal_ball_scenarios_scenario~",
                        column: x => x.scenario_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenarios",
                        principalColumn: "scenario_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crystal_ball_scenario_edges",
                schema: "public",
                columns: table => new
                {
                    edge_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_node_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_node_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relationship = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    impact_direction = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    impact_strength = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rationale = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_scenario_edges", x => x.edge_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenario_edges_crystal_ball_scenario_nodes_fro~",
                        column: x => x.from_node_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenario_nodes",
                        principalColumn: "node_id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenario_edges_crystal_ball_scenario_nodes_to_~",
                        column: x => x.to_node_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenario_nodes",
                        principalColumn: "node_id");
                    table.ForeignKey(
                        name: "FK_crystal_ball_scenario_edges_crystal_ball_scenarios_scenario~",
                        column: x => x.scenario_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_scenarios",
                        principalColumn: "scenario_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_ai_attempts_analysis_id",
                schema: "public",
                table: "crystal_ball_ai_attempts",
                column: "analysis_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_analyses_member_created",
                schema: "public",
                table: "crystal_ball_analyses",
                columns: new[] { "member_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_cb_analyses_parent",
                schema: "public",
                table: "crystal_ball_analyses",
                column: "parent_analysis_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_analyses_status",
                schema: "public",
                table: "crystal_ball_analyses",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_cb_analyses_idempotency",
                schema: "public",
                table: "crystal_ball_analyses",
                columns: new[] { "member_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_historical_events_reference_key",
                schema: "public",
                table: "crystal_ball_historical_events",
                column: "reference_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_cb_portfolio_impacts_holding",
                schema: "public",
                table: "crystal_ball_portfolio_impacts",
                column: "holding_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_portfolio_impacts_scenario",
                schema: "public",
                table: "crystal_ball_portfolio_impacts",
                column: "scenario_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_portfolio_impacts_subsector",
                schema: "public",
                table: "crystal_ball_portfolio_impacts",
                column: "omm_subsector_id");

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_portfolio_impacts_omm_sector_id",
                schema: "public",
                table: "crystal_ball_portfolio_impacts",
                column: "omm_sector_id");

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_recommendations_scenario_id",
                schema: "public",
                table: "crystal_ball_recommendations",
                column: "scenario_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_scenario_edges_from_node",
                schema: "public",
                table: "crystal_ball_scenario_edges",
                column: "from_node_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_scenario_edges_scenario",
                schema: "public",
                table: "crystal_ball_scenario_edges",
                column: "scenario_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_scenario_edges_to_node",
                schema: "public",
                table: "crystal_ball_scenario_edges",
                column: "to_node_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_scenario_nodes_scenario",
                schema: "public",
                table: "crystal_ball_scenario_nodes",
                column: "scenario_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_scenario_nodes_sector",
                schema: "public",
                table: "crystal_ball_scenario_nodes",
                column: "omm_sector_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_scenario_nodes_subsector",
                schema: "public",
                table: "crystal_ball_scenario_nodes",
                column: "omm_subsector_id");

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_scenarios_analysis_id",
                schema: "public",
                table: "crystal_ball_scenarios",
                column: "analysis_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_sector_impacts_scenario",
                schema: "public",
                table: "crystal_ball_sector_impacts",
                column: "scenario_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_sector_impacts_sector",
                schema: "public",
                table: "crystal_ball_sector_impacts",
                column: "omm_sector_id");

            migrationBuilder.CreateIndex(
                name: "idx_cb_sector_impacts_subsector",
                schema: "public",
                table: "crystal_ball_sector_impacts",
                column: "omm_subsector_id");

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_sources_analysis_id",
                schema: "public",
                table: "crystal_ball_sources",
                column: "analysis_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crystal_ball_ai_attempts",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_historical_events",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_portfolio_impacts",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_recommendations",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_scenario_edges",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_sector_impacts",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_sources",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_scenario_nodes",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_scenarios",
                schema: "public");

            migrationBuilder.DropTable(
                name: "crystal_ball_analyses",
                schema: "public");
        }
    }
}
