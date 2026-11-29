using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMM.Public.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalBallFeedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "crystal_ball_feedback",
                schema: "public",
                columns: table => new
                {
                    feedback_id = table.Column<Guid>(type: "uuid", nullable: false),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false),
                    comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crystal_ball_feedback", x => x.feedback_id);
                    table.CheckConstraint("CK_crystal_ball_feedback_rating", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_crystal_ball_feedback_crystal_ball_analyses_analysis_id",
                        column: x => x.analysis_id,
                        principalSchema: "public",
                        principalTable: "crystal_ball_analyses",
                        principalColumn: "analysis_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_cb_feedback_analysis",
                schema: "public",
                table: "crystal_ball_feedback",
                column: "analysis_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crystal_ball_feedback",
                schema: "public");
        }
    }
}
