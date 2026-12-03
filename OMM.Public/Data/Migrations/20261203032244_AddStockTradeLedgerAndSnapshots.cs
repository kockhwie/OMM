using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStockTradeLedgerAndSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StockTrade",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MineId = table.Column<Guid>(type: "uuid", nullable: true),
                    StockId = table.Column<int>(type: "integer", nullable: true),
                    EntryType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TradeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    NativeCurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    GrossTradeAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TotalFeeAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetTradeAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    FeeEntryMode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    AppliedBrokerProfileCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    AppliedBrokerProfileName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    FxTargetCurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    AppliedFxRate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: true),
                    FxRateDate = table.Column<DateOnly>(type: "date", nullable: true),
                    FxSourceKind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    FxSourceReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ConvertedNetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    ReplacesTradeId = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    VoidReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTrade", x => x.Id);
                    table.UniqueConstraint("AK_StockTrade_UserId_Id", x => new { x.UserId, x.Id });
                    table.CheckConstraint("CK_StockTrade_Amounts", "\"UnitPrice\" >= 0 AND \"GrossTradeAmount\" >= 0 AND \"TotalFeeAmount\" >= 0 AND \"NetTradeAmount\" >= 0");
                    table.CheckConstraint("CK_StockTrade_EntryType", "\"EntryType\" IN ('Buy','Sell','OpeningBalance')");
                    table.CheckConstraint("CK_StockTrade_FeeEntryMode", "\"FeeEntryMode\" IN ('Estimated','AdjustedLines','ManualTotal','None')");
                    table.CheckConstraint("CK_StockTrade_FxRate", "\"AppliedFxRate\" IS NULL OR \"AppliedFxRate\" > 0");
                    table.CheckConstraint("CK_StockTrade_FxSourceKind", "\"FxSourceKind\" IS NULL OR \"FxSourceKind\" IN ('SameCurrency','AdminReference','ManualOverride','ManualEntry','Unavailable')");
                    table.CheckConstraint("CK_StockTrade_Quantity", "\"Quantity\" > 0");
                    table.CheckConstraint("CK_StockTrade_Status", "\"Status\" IN ('Active','Voided')");
                    table.ForeignKey(
                        name: "FK_StockTrade_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockTrade_Mine_MineId",
                        column: x => x.MineId,
                        principalTable: "Mine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_StockTrade_StockTrade_ReplacesTradeId",
                        column: x => x.ReplacesTradeId,
                        principalTable: "StockTrade",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_StockTrade_Stock_StockId",
                        column: x => x.StockId,
                        principalTable: "Stock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTradeFeeLine",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StockTradeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    RuleCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BasisCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    RateOrAmountSnapshot = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    EstimatedAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    SourceKind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    IsOverridden = table.Column<bool>(type: "boolean", nullable: false),
                    CopiedRuleSnapshotJson = table.Column<string>(type: "jsonb", nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTradeFeeLine", x => x.Id);
                    table.CheckConstraint("CK_StockTradeFeeLine_Amounts", "\"Amount\" >= 0 AND (\"EstimatedAmount\" IS NULL OR \"EstimatedAmount\" >= 0)");
                    table.CheckConstraint("CK_StockTradeFeeLine_SourceKind", "\"SourceKind\" IN ('Estimated','Overridden','Manual')");
                    table.ForeignKey(
                        name: "FK_StockTradeFeeLine_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockTradeFeeLine_StockTrade_UserId_StockTradeId",
                        columns: x => new { x.UserId, x.StockTradeId },
                        principalTable: "StockTrade",
                        principalColumns: new[] { "UserId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_MineId",
                table: "StockTrade",
                column: "MineId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_ReplacesTradeId",
                table: "StockTrade",
                column: "ReplacesTradeId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_StockId",
                table: "StockTrade",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_UserId_Id",
                table: "StockTrade",
                columns: new[] { "UserId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_UserId_IsDeleted",
                table: "StockTrade",
                columns: new[] { "UserId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_UserId_MineId_TradeDate",
                table: "StockTrade",
                columns: new[] { "UserId", "MineId", "TradeDate" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_UserId_Status_TradeDate",
                table: "StockTrade",
                columns: new[] { "UserId", "Status", "TradeDate" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTrade_UserId_StockId_TradeDate",
                table: "StockTrade",
                columns: new[] { "UserId", "StockId", "TradeDate" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTradeFeeLine_UserId_Id",
                table: "StockTradeFeeLine",
                columns: new[] { "UserId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTradeFeeLine_UserId_IsDeleted",
                table: "StockTradeFeeLine",
                columns: new[] { "UserId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTradeFeeLine_UserId_StockTradeId_SortOrder",
                table: "StockTradeFeeLine",
                columns: new[] { "UserId", "StockTradeId", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockTradeFeeLine");

            migrationBuilder.DropTable(
                name: "StockTrade");
        }
    }
}
