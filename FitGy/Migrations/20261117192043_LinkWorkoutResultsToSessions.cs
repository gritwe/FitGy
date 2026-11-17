using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class LinkWorkoutResultsToSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WorkoutSessionId",
                table: "WorkoutResults",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutResults_WorkoutSessionId",
                table: "WorkoutResults",
                column: "WorkoutSessionId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_WorkoutSessions_WorkoutSessionId",
                table: "WorkoutResults",
                column: "WorkoutSessionId",
                principalTable: "WorkoutSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_WorkoutSessions_WorkoutSessionId",
                table: "WorkoutResults");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutResults_WorkoutSessionId",
                table: "WorkoutResults");

            migrationBuilder.DropColumn(
                name: "WorkoutSessionId",
                table: "WorkoutResults");
        }
    }
}
