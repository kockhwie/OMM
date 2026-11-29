using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalBallAiIncidents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crystal_ball_ai_incidents",
                schema: "public",
                columns: table => new
                {
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    summary = table.Column<string>(type: "text", nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_user_id = table.Column<string>(type: "text", nullable: true),
                    resolved_by_user_id = table.Column<string>(type: "text", nullable: true),
                    resolution_notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_ai_incidents", x => x.incident_id);
                });

            migrationBuilder.CreateIndex(
                name: "idx_cb_ai_incidents_provider_model_opened",
                schema: "public",
                table: "crystal_ball_ai_incidents",
                columns: new[] { "provider", "model", "opened_at" });

            migrationBuilder.CreateIndex(
                name: "idx_cb_ai_incidents_status_opened",
                schema: "public",
                table: "crystal_ball_ai_incidents",
                columns: new[] { "resolved_at", "opened_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crystal_ball_ai_incidents",
                schema: "public");
        }
    }
}
