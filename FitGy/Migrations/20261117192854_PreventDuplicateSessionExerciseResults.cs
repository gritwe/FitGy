using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class PreventDuplicateSessionExerciseResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutResults_WorkoutSessionId",
                table: "WorkoutResults");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutResults_WorkoutSessionId_ExerciseId",
                table: "WorkoutResults",
                columns: new[] { "WorkoutSessionId", "ExerciseId" },
                unique: true,
                filter: "\"WorkoutSessionId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutResults_WorkoutSessionId_ExerciseId",
                table: "WorkoutResults");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutResults_WorkoutSessionId",
                table: "WorkoutResults",
                column: "WorkoutSessionId");
        }
    }
}
