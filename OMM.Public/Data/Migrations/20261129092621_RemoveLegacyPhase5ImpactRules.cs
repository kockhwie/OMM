using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacyPhase5ImpactRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Phase5ImpactRule",
                schema: "public");

            migrationBuilder.DropTable(
                name: "Phase5EventTypeRule",
                schema: "public");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Phase5EventTypeRule",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EffectiveTo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsSensitive = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Phase5EventTypeRule", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Phase5ImpactRule",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Assumptions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    Direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EffectiveTo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EventTypeRuleId = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    MalaysiaRelevant = table.Column<bool>(type: "boolean", nullable: false),
                    SourceEntityKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    SourceEntityType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Strength = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TargetEntityKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    TargetEntityType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TimeHorizon = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    TransmissionMechanism = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Phase5ImpactRule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Phase5ImpactRule_Phase5EventTypeRule_EventTypeRuleId",
                        column: x => x.EventTypeRuleId,
                        principalSchema: "public",
                        principalTable: "Phase5EventTypeRule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "public",
                table: "Phase5EventTypeRule",
                columns: new[] { "Id", "Code", "CreatedAt", "DisplayName", "EffectiveFrom", "EffectiveTo", "IsActive", "IsSensitive", "Version" },
                values: new object[,]
                {
                    { 1, "RATE_CHANGE", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Interest-rate change", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, false, 1 },
                    { 2, "COMMODITY_MOVE", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Commodity price movement", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, false, 1 },
                    { 3, "GOVERNANCE_EVENT", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Governance or regulatory event", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, true, 1 }
                });

            migrationBuilder.InsertData(
                schema: "public",
                table: "Phase5ImpactRule",
                columns: new[] { "Id", "Assumptions", "CreatedAt", "CreatedByUserId", "Direction", "EffectiveFrom", "EffectiveTo", "EventTypeRuleId", "IsActive", "MalaysiaRelevant", "SourceEntityKey", "SourceEntityType", "Strength", "TargetEntityKey", "TargetEntityType", "TimeHorizon", "TransmissionMechanism", "Version" },
                values: new object[,]
                {
                    { 1L, null, new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "Mixed", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 1, true, true, "POLICY_RATE", "Rate", "Moderate", "BANKING", "Sector", "MediumTerm", "Funding cost and credit demand", 1 },
                    { 2L, null, new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "Positive", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 2, true, true, "CRUDE_PALM_OIL", "Commodity", "Moderate", "PLANTATION", "Sector", "ShortTerm", "Export revenue and margin", 1 },
                    { 3L, null, new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "Negative", new DateTimeOffset(new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 3, true, true, "REGULATORY_ACTION", "Event", "Material", "EXPOSURE_REVIEW", "Portfolio", "ShortTerm", "Uncertainty and valuation sensitivity", 1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Phase5EventTypeRule_Code_Version",
                schema: "public",
                table: "Phase5EventTypeRule",
                columns: new[] { "Code", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Phase5EventTypeRule_IsActive_EffectiveFrom_EffectiveTo",
                schema: "public",
                table: "Phase5EventTypeRule",
                columns: new[] { "IsActive", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_Phase5ImpactRule_EventTypeRuleId_SourceEntityType_SourceEnt~",
                schema: "public",
                table: "Phase5ImpactRule",
                columns: new[] { "EventTypeRuleId", "SourceEntityType", "SourceEntityKey", "TargetEntityType", "TargetEntityKey", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Phase5ImpactRule_IsActive_EffectiveFrom_EffectiveTo",
                schema: "public",
                table: "Phase5ImpactRule",
                columns: new[] { "IsActive", "EffectiveFrom", "EffectiveTo" });
        }
    }
}
