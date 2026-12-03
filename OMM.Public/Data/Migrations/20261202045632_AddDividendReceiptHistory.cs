using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDividendReceiptHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DividendReceipt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StockId = table.Column<int>(type: "integer", nullable: false),
                    DividendDistributionId = table.Column<int>(type: "integer", nullable: true),
                    ExDate = table.Column<DateOnly>(type: "date", nullable: true),
                    RecordDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SharesAtRecordDate = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxWithheldAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DividendReceipt", x => x.Id);
                    table.UniqueConstraint("AK_DividendReceipt_UserId_Id", x => new { x.UserId, x.Id });
                    table.CheckConstraint("CK_DividendReceipt_Amounts", "\"GrossAmount\" >= 0 AND \"TaxWithheldAmount\" >= 0 AND \"NetAmount\" >= 0 AND \"GrossAmount\" = \"TaxWithheldAmount\" + \"NetAmount\"");
                    table.CheckConstraint("CK_DividendReceipt_Shares", "\"SharesAtRecordDate\" > 0");
                    table.ForeignKey(
                        name: "FK_DividendReceipt_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DividendReceipt_DividendDistribution_DividendDistributionId",
                        column: x => x.DividendDistributionId,
                        principalSchema: "public",
                        principalTable: "DividendDistribution",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DividendReceipt_Stock_StockId",
                        column: x => x.StockId,
                        principalTable: "Stock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DividendReceiptComponent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DividendReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    DividendDistributionComponentId = table.Column<int>(type: "integer", nullable: true),
                    DividendTaxTreatmentRuleId = table.Column<int>(type: "integer", nullable: true),
                    ComponentTypeCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DisplayLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TaxCategoryCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    GrossAmountPerShare = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxWithheldAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    AppliedMethodCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    AppliedRatePercent = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    AppliedTaxRuleSnapshotJson = table.Column<string>(type: "jsonb", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DividendReceiptComponent", x => x.Id);
                    table.CheckConstraint("CK_DividendReceiptComponent_Amounts", "\"GrossAmountPerShare\" >= 0 AND \"GrossAmount\" >= 0 AND \"TaxWithheldAmount\" >= 0 AND \"NetAmount\" >= 0 AND \"GrossAmount\" = \"TaxWithheldAmount\" + \"NetAmount\"");
                    table.CheckConstraint("CK_DividendReceiptComponent_Rate", "\"AppliedRatePercent\" IS NULL OR (\"AppliedRatePercent\" >= 0 AND \"AppliedRatePercent\" <= 100)");
                    table.ForeignKey(
                        name: "FK_DividendReceiptComponent_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DividendReceiptComponent_DividendDistributionComponent_Divi~",
                        column: x => x.DividendDistributionComponentId,
                        principalSchema: "public",
                        principalTable: "DividendDistributionComponent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DividendReceiptComponent_DividendReceipt_UserId_DividendRec~",
                        columns: x => new { x.UserId, x.DividendReceiptId },
                        principalTable: "DividendReceipt",
                        principalColumns: new[] { "UserId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DividendReceiptComponent_DividendTaxTreatmentRule_DividendT~",
                        column: x => x.DividendTaxTreatmentRuleId,
                        principalSchema: "public",
                        principalTable: "DividendTaxTreatmentRule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceipt_DividendDistributionId",
                table: "DividendReceipt",
                column: "DividendDistributionId");

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceipt_StockId",
                table: "DividendReceipt",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceipt_UserId_Id",
                table: "DividendReceipt",
                columns: new[] { "UserId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceipt_UserId_IsDeleted",
                table: "DividendReceipt",
                columns: new[] { "UserId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceipt_UserId_StockId_PaymentDate",
                table: "DividendReceipt",
                columns: new[] { "UserId", "StockId", "PaymentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceiptComponent_DividendDistributionComponentId",
                table: "DividendReceiptComponent",
                column: "DividendDistributionComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceiptComponent_DividendTaxTreatmentRuleId",
                table: "DividendReceiptComponent",
                column: "DividendTaxTreatmentRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceiptComponent_UserId_DividendReceiptId_SortOrder",
                table: "DividendReceiptComponent",
                columns: new[] { "UserId", "DividendReceiptId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceiptComponent_UserId_Id",
                table: "DividendReceiptComponent",
                columns: new[] { "UserId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DividendReceiptComponent_UserId_IsDeleted",
                table: "DividendReceiptComponent",
                columns: new[] { "UserId", "IsDeleted" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DividendReceiptComponent");

            migrationBuilder.DropTable(
                name: "DividendReceipt");
        }
    }
}
