using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeFeeSchedulesAndBrokerPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BrokerFeePlan",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProfileCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CountryId = table.Column<int>(type: "integer", nullable: true),
                    ExchangeId = table.Column<int>(type: "integer", nullable: true),
                    MarketId = table.Column<int>(type: "integer", nullable: true),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("PK_BrokerFeePlan", x => x.Id);
                    table.CheckConstraint("CK_BrokerFeePlan_Validity", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                    table.ForeignKey(
                        name: "FK_BrokerFeePlan_Country_CountryId",
                        column: x => x.CountryId,
                        principalTable: "Country",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BrokerFeePlan_Exchange_ExchangeId",
                        column: x => x.ExchangeId,
                        principalTable: "Exchange",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BrokerFeePlan_Market_MarketId",
                        column: x => x.MarketId,
                        principalTable: "Market",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarketTradeFeeRule",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CountryId = table.Column<int>(type: "integer", nullable: true),
                    ExchangeId = table.Column<int>(type: "integer", nullable: true),
                    MarketId = table.Column<int>(type: "integer", nullable: true),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    SecurityType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Basis = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RateOrAmount = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    AppliesTo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Minimum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Maximum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Rounding = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DependsOnRuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    BlockSize = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("PK_MarketTradeFeeRule", x => x.Id);
                    table.CheckConstraint("CK_MarketTradeFeeRule_Bounds", "(\"Minimum\" IS NULL OR \"Minimum\" >= 0) AND (\"Maximum\" IS NULL OR \"Maximum\" >= 0) AND (\"Minimum\" IS NULL OR \"Maximum\" IS NULL OR \"Minimum\" <= \"Maximum\")");
                    table.CheckConstraint("CK_MarketTradeFeeRule_Rate", "\"RateOrAmount\" >= 0");
                    table.CheckConstraint("CK_MarketTradeFeeRule_Validity", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                    table.ForeignKey(
                        name: "FK_MarketTradeFeeRule_Country_CountryId",
                        column: x => x.CountryId,
                        principalTable: "Country",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarketTradeFeeRule_Exchange_ExchangeId",
                        column: x => x.ExchangeId,
                        principalTable: "Exchange",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarketTradeFeeRule_Market_MarketId",
                        column: x => x.MarketId,
                        principalTable: "Market",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BrokerFeePlanMarketOverride",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BrokerFeePlanId = table.Column<int>(type: "integer", nullable: false),
                    MarketRuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Treatment = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CustomLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CustomBasis = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    CustomRateOrAmount = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    CustomAppliesTo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    CustomMinimum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CustomMaximum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CustomRounding = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    CustomDependsOnRuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CustomBlockSize = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Explanation = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrokerFeePlanMarketOverride", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrokerFeePlanMarketOverride_BrokerFeePlan_BrokerFeePlanId",
                        column: x => x.BrokerFeePlanId,
                        principalSchema: "public",
                        principalTable: "BrokerFeePlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BrokerFeePlanRule",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BrokerFeePlanId = table.Column<int>(type: "integer", nullable: false),
                    RouteCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    RouteLabel = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    RuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Basis = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RateOrAmount = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    AppliesTo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Minimum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Maximum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Rounding = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DependsOnRuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    BlockSize = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MinTradeValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MinInclusive = table.Column<bool>(type: "boolean", nullable: false),
                    MaxTradeValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxInclusive = table.Column<bool>(type: "boolean", nullable: false),
                    SecurityType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    SourceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrokerFeePlanRule", x => x.Id);
                    table.CheckConstraint("CK_BrokerFeePlanRule_Rate", "\"RateOrAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_BrokerFeePlanRule_BrokerFeePlan_BrokerFeePlanId",
                        column: x => x.BrokerFeePlanId,
                        principalSchema: "public",
                        principalTable: "BrokerFeePlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlan_CountryId",
                schema: "public",
                table: "BrokerFeePlan",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlan_ExchangeId",
                schema: "public",
                table: "BrokerFeePlan",
                column: "ExchangeId");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlan_IsActive_CurrencyCode_EffectiveFrom_Effective~",
                schema: "public",
                table: "BrokerFeePlan",
                columns: new[] { "IsActive", "CurrencyCode", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlan_MarketId",
                schema: "public",
                table: "BrokerFeePlan",
                column: "MarketId");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlan_ProfileCode_EffectiveFrom",
                schema: "public",
                table: "BrokerFeePlan",
                columns: new[] { "ProfileCode", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlanMarketOverride_BrokerFeePlanId_MarketRuleCode",
                schema: "public",
                table: "BrokerFeePlanMarketOverride",
                columns: new[] { "BrokerFeePlanId", "MarketRuleCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BrokerFeePlanRule_BrokerFeePlanId_SortOrder",
                schema: "public",
                table: "BrokerFeePlanRule",
                columns: new[] { "BrokerFeePlanId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTradeFeeRule_CountryId",
                schema: "public",
                table: "MarketTradeFeeRule",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketTradeFeeRule_ExchangeId",
                schema: "public",
                table: "MarketTradeFeeRule",
                column: "ExchangeId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketTradeFeeRule_IsActive_CurrencyCode_EffectiveFrom_Effe~",
                schema: "public",
                table: "MarketTradeFeeRule",
                columns: new[] { "IsActive", "CurrencyCode", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTradeFeeRule_MarketId",
                schema: "public",
                table: "MarketTradeFeeRule",
                column: "MarketId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BrokerFeePlanMarketOverride",
                schema: "public");

            migrationBuilder.DropTable(
                name: "BrokerFeePlanRule",
                schema: "public");

            migrationBuilder.DropTable(
                name: "MarketTradeFeeRule",
                schema: "public");

            migrationBuilder.DropTable(
                name: "BrokerFeePlan",
                schema: "public");
        }
    }
}
