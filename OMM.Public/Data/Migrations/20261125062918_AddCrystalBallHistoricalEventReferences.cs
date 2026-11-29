using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalBallHistoricalEventReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "disclaimer",
                schema: "public",
                table: "crystal_ball_scenarios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "monitoring_plan",
                schema: "public",
                table: "crystal_ball_scenarios",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "unverified_claim_paths",
                schema: "public",
                table: "crystal_ball_scenarios",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.CreateTable(
                name: "crystal_ball_historical_event_references",
                schema: "public",
                columns: table => new
                {
                    reference_id = table.Column<Guid>(type: "uuid", nullable: false),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    historical_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reference_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    event_name = table.Column<string>(type: "text", nullable: false),
                    event_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_historical_event_references", x => x.reference_id);
                    table.ForeignKey(
                        name: "FK_crystal_ball_historical_event_references_crystal_ball_analy~",
                        column: x => x.analysis_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_analyses",
                        principalColumn: "analysis_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_crystal_ball_historical_event_references_crystal_ball_histo~",
                        column: x => x.historical_event_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_historical_events",
                        principalColumn: "historical_event_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "idx_cb_historical_event_references_analysis",
                schema: "public",
                table: "crystal_ball_historical_event_references",
                column: "analysis_id");

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_historical_event_references_historical_event_id",
                schema: "public",
                table: "crystal_ball_historical_event_references",
                column: "historical_event_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crystal_ball_historical_event_references",
                schema: "public");

            migrationBuilder.DropColumn(
                name: "disclaimer",
                schema: "public",
                table: "crystal_ball_scenarios");

            migrationBuilder.DropColumn(
                name: "monitoring_plan",
                schema: "public",
                table: "crystal_ball_scenarios");

            migrationBuilder.DropColumn(
                name: "unverified_claim_paths",
                schema: "public",
                table: "crystal_ball_scenarios");
        }
    }
}
