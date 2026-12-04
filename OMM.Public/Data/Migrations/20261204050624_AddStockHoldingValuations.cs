using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStockHoldingValuations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Mine_UserId_Id",
                table: "Mine",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.CreateTable(
                name: "StockHoldingValuation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MineId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ValuationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PricePerShare = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    NativeCurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ReplacesValuationId = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    VoidReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockHoldingValuation", x => x.Id);
                    table.CheckConstraint("CK_StockHoldingValuation_Action", "\"Action\" IN ('PriceOverride','ResetToSharedReference')");
                    table.CheckConstraint("CK_StockHoldingValuation_Price", "(\"Action\" = 'PriceOverride' AND \"PricePerShare\" > 0) OR (\"Action\" = 'ResetToSharedReference' AND \"PricePerShare\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_StockHoldingValuation_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockHoldingValuation_Mine_UserId_MineId",
                        columns: x => new { x.UserId, x.MineId },
                        principalTable: "Mine",
                        principalColumns: new[] { "UserId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockHoldingValuation_UserId_Id",
                table: "StockHoldingValuation",
                columns: new[] { "UserId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockHoldingValuation_UserId_IsDeleted",
                table: "StockHoldingValuation",
                columns: new[] { "UserId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_StockHoldingValuation_UserId_MineId_ValuationDate_CreatedAt",
                table: "StockHoldingValuation",
                columns: new[] { "UserId", "MineId", "ValuationDate", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockHoldingValuation");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Mine_UserId_Id",
                table: "Mine");
        }
    }
}
