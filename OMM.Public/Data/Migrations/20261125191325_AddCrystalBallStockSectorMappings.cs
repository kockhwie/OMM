using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalBallStockSectorMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crystal_ball_stock_sector_mappings",
                schema: "public",
                columns: table => new
                {
                    mapping_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_id = table.Column<int>(type: "integer", nullable: false),
                    scenario_theme = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sector_id = table.Column<int>(type: "integer", nullable: false),
                    subsector_id = table.Column<int>(type: "integer", nullable: true),
                    relevance_score = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by_user_id = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    modified_by_user_id = table.Column<string>(type: "text", nullable: true),
                    modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by_user_id = table.Column<string>(type: "text", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_stock_sector_mappings", x => x.mapping_id);
                    table.CheckConstraint("ck_cb_stock_sector_mappings_relevance_score", "\"relevance_score\" >= 0 AND \"relevance_score\" <= 1");
                    table.ForeignKey(
                        name: "FK_crystal_ball_stock_sector_mappings_Sector_sector_id",
                        column: x => x.sector_id,
                        principalTable: "Sector",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crystal_ball_stock_sector_mappings_Stock_stock_id",
                        column: x => x.stock_id,
                        principalTable: "Stock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crystal_ball_stock_sector_mappings_SubSector_subsector_id",
                        column: x => x.subsector_id,
                        principalTable: "SubSector",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "idx_cb_stock_sector_mappings_active_stock",
                schema: "public",
                table: "crystal_ball_stock_sector_mappings",
                columns: new[] { "is_active", "stock_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_stock_sector_mappings_sector_id",
                schema: "public",
                table: "crystal_ball_stock_sector_mappings",
                column: "sector_id");

            migrationBuilder.CreateIndex(
                name: "IX_crystal_ball_stock_sector_mappings_subsector_id",
                schema: "public",
                table: "crystal_ball_stock_sector_mappings",
                column: "subsector_id");

            migrationBuilder.CreateIndex(
                name: "ux_cb_stock_sector_mappings_stock_theme",
                schema: "public",
                table: "crystal_ball_stock_sector_mappings",
                columns: new[] { "stock_id", "scenario_theme" },
                unique: true,
                filter: "\"is_deleted\" = FALSE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crystal_ball_stock_sector_mappings",
                schema: "public");
        }
    }
}
