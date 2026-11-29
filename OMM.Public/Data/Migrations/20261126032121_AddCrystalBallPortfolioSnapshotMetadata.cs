using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalBallPortfolioSnapshotMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "portfolio_snapshot_captured_at",
                schema: "public",
                table: "crystal_ball_analyses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "portfolio_snapshot_version",
                schema: "public",
                table: "crystal_ball_analyses",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "portfolio_snapshot_captured_at",
                schema: "public",
                table: "crystal_ball_analyses");

            migrationBuilder.DropColumn(
                name: "portfolio_snapshot_version",
                schema: "public",
                table: "crystal_ball_analyses");
        }
    }
}
