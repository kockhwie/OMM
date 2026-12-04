using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStockSecurityTypesAndListingVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LastIdentityCorrectionNote",
                table: "Stock",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListingChangeNote",
                table: "Stock",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ListingEffectiveFrom",
                table: "Stock",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ListingEndedOn",
                table: "Stock",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecurityType",
                table: "Stock",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Unclassified");

            migrationBuilder.AddColumn<int>(
                name: "SuccessorStockId",
                table: "Stock",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WarrantConversionRatio",
                table: "Stock",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WarrantExercisePrice",
                table: "Stock",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "WarrantExpiryDate",
                table: "Stock",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WarrantUnderlyingStockId",
                table: "Stock",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stock_SuccessorStockId",
                table: "Stock",
                column: "SuccessorStockId");

            migrationBuilder.CreateIndex(
                name: "IX_Stock_WarrantUnderlyingStockId",
                table: "Stock",
                column: "WarrantUnderlyingStockId");

            migrationBuilder.AddForeignKey(
                name: "FK_Stock_Stock_SuccessorStockId",
                table: "Stock",
                column: "SuccessorStockId",
                principalTable: "Stock",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Stock_Stock_WarrantUnderlyingStockId",
                table: "Stock",
                column: "WarrantUnderlyingStockId",
                principalTable: "Stock",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Stock_Stock_SuccessorStockId",
                table: "Stock");

            migrationBuilder.DropForeignKey(
                name: "FK_Stock_Stock_WarrantUnderlyingStockId",
                table: "Stock");

            migrationBuilder.DropIndex(
                name: "IX_Stock_SuccessorStockId",
                table: "Stock");

            migrationBuilder.DropIndex(
                name: "IX_Stock_WarrantUnderlyingStockId",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "LastIdentityCorrectionNote",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "ListingChangeNote",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "ListingEffectiveFrom",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "ListingEndedOn",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "SecurityType",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "SuccessorStockId",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "WarrantConversionRatio",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "WarrantExercisePrice",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "WarrantExpiryDate",
                table: "Stock");

            migrationBuilder.DropColumn(
                name: "WarrantUnderlyingStockId",
                table: "Stock");
        }
    }
}
