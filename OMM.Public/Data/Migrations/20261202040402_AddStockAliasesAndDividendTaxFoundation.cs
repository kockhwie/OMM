using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStockAliasesAndDividendTaxFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DividendDistribution",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StockId = table.Column<int>(type: "integer", nullable: false),
                    DeclarationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RecordDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ModifiedByUserId = table.Column<string>(type: "text", nullable: true),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedByUserId = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DividendDistribution", x => x.Id);
                    table.CheckConstraint("CK_DividendDistribution_Status", "\"Status\" IN ('Draft','Confirmed','Cancelled')");
                    table.ForeignKey(
                        name: "FK_DividendDistribution_Stock_StockId",
                        column: x => x.StockId,
                        principalTable: "Stock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DividendTaxTreatmentRule",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JurisdictionCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    TaxCategoryCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    HolderCategoryCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ResidencyCode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CalculationMethodCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    RatePercent = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    ThresholdAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    ThresholdCurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    RuleParametersJson = table.Column<string>(type: "jsonb", nullable: true),
                    IsFinalTax = table.Column<bool>(type: "boolean", nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ModifiedByUserId = table.Column<string>(type: "text", nullable: true),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedByUserId = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DividendTaxTreatmentRule", x => x.Id);
                    table.CheckConstraint("CK_DividendTaxTreatmentRule_Rate", "\"RatePercent\" IS NULL OR (\"RatePercent\" >= 0 AND \"RatePercent\" <= 100)");
                    table.CheckConstraint("CK_DividendTaxTreatmentRule_Threshold", "\"ThresholdAmount\" IS NULL OR \"ThresholdAmount\" >= 0");
                    table.CheckConstraint("CK_DividendTaxTreatmentRule_Validity", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                });

            migrationBuilder.CreateTable(
                name: "StockAlias",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StockId = table.Column<int>(type: "integer", nullable: false),
                    AliasText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AliasType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    Source = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_StockAlias", x => x.Id);
                    table.CheckConstraint("CK_StockAlias_Validity", "\"ValidTo\" IS NULL OR \"ValidFrom\" IS NULL OR \"ValidTo\" >= \"ValidFrom\"");
                    table.ForeignKey(
                        name: "FK_StockAlias_Stock_StockId",
                        column: x => x.StockId,
                        principalTable: "Stock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DividendDistributionComponent",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DividendDistributionId = table.Column<int>(type: "integer", nullable: false),
                    ComponentTypeCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DisplayLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GrossAmountPerShare = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TaxCategoryCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DividendDistributionComponent", x => x.Id);
                    table.CheckConstraint("CK_DividendDistributionComponent_GrossAmount", "\"GrossAmountPerShare\" >= 0");
                    table.ForeignKey(
                        name: "FK_DividendDistributionComponent_DividendDistribution_Dividend~",
                        column: x => x.DividendDistributionId,
                        principalSchema: "public",
                        principalTable: "DividendDistribution",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DividendDistribution_StockId_ExDate",
                schema: "public",
                table: "DividendDistribution",
                columns: new[] { "StockId", "ExDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DividendDistributionComponent_DividendDistributionId_SortOr~",
                schema: "public",
                table: "DividendDistributionComponent",
                columns: new[] { "DividendDistributionId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_DividendTaxTreatmentRule_IsActive_EffectiveFrom_EffectiveTo",
                schema: "public",
                table: "DividendTaxTreatmentRule",
                columns: new[] { "IsActive", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_DividendTaxTreatmentRule_JurisdictionCode_TaxCategoryCode_H~",
                schema: "public",
                table: "DividendTaxTreatmentRule",
                columns: new[] { "JurisdictionCode", "TaxCategoryCode", "HolderCategoryCode", "ResidencyCode", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockAlias_AliasText",
                schema: "public",
                table: "StockAlias",
                column: "AliasText");

            migrationBuilder.CreateIndex(
                name: "IX_StockAlias_StockId_IsActive",
                schema: "public",
                table: "StockAlias",
                columns: new[] { "StockId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DividendDistributionComponent",
                schema: "public");

            migrationBuilder.DropTable(
                name: "DividendTaxTreatmentRule",
                schema: "public");

            migrationBuilder.DropTable(
                name: "StockAlias",
                schema: "public");

            migrationBuilder.DropTable(
                name: "DividendDistribution",
                schema: "public");
        }
    }
}
