using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStockCatalogImportHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StockCatalogImportBatch",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    FileSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AsOfDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReconcileMarketId = table.Column<int>(type: "integer", nullable: true),
                    InsertedCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedCount = table.Column<int>(type: "integer", nullable: false),
                    UnchangedCount = table.Column<int>(type: "integer", nullable: false),
                    SuccessorCount = table.Column<int>(type: "integer", nullable: false),
                    DeactivatedCount = table.Column<int>(type: "integer", nullable: false),
                    ReversedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReversedByUserId = table.Column<string>(type: "text", nullable: true),
                    ReversalNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ModifiedByUserId = table.Column<string>(type: "text", nullable: true),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedByUserId = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCatalogImportBatch", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockCatalogImportBatch_Market_ReconcileMarketId",
                        column: x => x.ReconcileMarketId,
                        principalTable: "Market",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "StockCatalogImportChange",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockId = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    BeforeSnapshotJson = table.Column<string>(type: "jsonb", nullable: true),
                    AfterSnapshotJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCatalogImportChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockCatalogImportChange_StockCatalogImportBatch_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "public",
                        principalTable: "StockCatalogImportBatch",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StockCatalogImportChange_Stock_StockId",
                        column: x => x.StockId,
                        principalTable: "Stock",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockCatalogImportBatch_CreatedAt",
                schema: "public",
                table: "StockCatalogImportBatch",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_StockCatalogImportBatch_FileSha256",
                schema: "public",
                table: "StockCatalogImportBatch",
                column: "FileSha256");

            migrationBuilder.CreateIndex(
                name: "IX_StockCatalogImportBatch_ReconcileMarketId",
                schema: "public",
                table: "StockCatalogImportBatch",
                column: "ReconcileMarketId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCatalogImportChange_BatchId",
                schema: "public",
                table: "StockCatalogImportChange",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCatalogImportChange_StockId",
                schema: "public",
                table: "StockCatalogImportChange",
                column: "StockId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockCatalogImportChange",
                schema: "public");

            migrationBuilder.DropTable(
                name: "StockCatalogImportBatch",
                schema: "public");
        }
    }
}
