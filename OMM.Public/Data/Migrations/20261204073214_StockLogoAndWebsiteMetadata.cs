using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class StockLogoAndWebsiteMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompanyWebsite",
                table: "Stock",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StockLogoAsset",
                columns: table => new
                {
                    StockId = table.Column<int>(type: "integer", nullable: false),
                    ImageData = table.Column<byte[]>(type: "bytea", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockLogoAsset", x => x.StockId);
                    table.CheckConstraint("CK_StockLogoAsset_ContentType", "\"ContentType\" IN ('image/jpeg', 'image/png')");
                    table.CheckConstraint("CK_StockLogoAsset_ImageData_Size", "octet_length(\"ImageData\") <= 524288");
                    table.ForeignKey(
                        name: "FK_StockLogoAsset_Stock_StockId",
                        column: x => x.StockId,
                        principalTable: "Stock",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockLogoAsset");

            migrationBuilder.DropColumn(
                name: "CompanyWebsite",
                table: "Stock");
        }
    }
}
