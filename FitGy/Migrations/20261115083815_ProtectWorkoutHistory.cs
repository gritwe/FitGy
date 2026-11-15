using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class ProtectWorkoutHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlanWorkouts_Exercises_ExerciseId",
                table: "PlanWorkouts");

            migrationBuilder.DropForeignKey(
                name: "FK_PlanWorkouts_Workouts_WorkoutId",
                table: "PlanWorkouts");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_Exercises_ExerciseId",
                table: "WorkoutResults");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_Workouts_WorkoutId",
                table: "WorkoutResults");

            migrationBuilder.DropForeignKey(
                name: "FK_Workouts_WorkoutPrograms_WorkoutProgramId",
                table: "Workouts");

            migrationBuilder.AddForeignKey(
                name: "FK_PlanWorkouts_Exercises_ExerciseId",
                table: "PlanWorkouts",
                column: "ExerciseId",
                principalTable: "Exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlanWorkouts_Workouts_WorkoutId",
                table: "PlanWorkouts",
                column: "WorkoutId",
                principalTable: "Workouts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_Exercises_ExerciseId",
                table: "WorkoutResults",
                column: "ExerciseId",
                principalTable: "Exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_Workouts_WorkoutId",
                table: "WorkoutResults",
                column: "WorkoutId",
                principalTable: "Workouts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Workouts_WorkoutPrograms_WorkoutProgramId",
                table: "Workouts",
                column: "WorkoutProgramId",
                principalTable: "WorkoutPrograms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlanWorkouts_Exercises_ExerciseId",
                table: "PlanWorkouts");

            migrationBuilder.DropForeignKey(
                name: "FK_PlanWorkouts_Workouts_WorkoutId",
                table: "PlanWorkouts");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_Exercises_ExerciseId",
                table: "WorkoutResults");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_Workouts_WorkoutId",
                table: "WorkoutResults");

            migrationBuilder.DropForeignKey(
                name: "FK_Workouts_WorkoutPrograms_WorkoutProgramId",
                table: "Workouts");

            migrationBuilder.AddForeignKey(
                name: "FK_PlanWorkouts_Exercises_ExerciseId",
                table: "PlanWorkouts",
                column: "ExerciseId",
                principalTable: "Exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlanWorkouts_Workouts_WorkoutId",
                table: "PlanWorkouts",
                column: "WorkoutId",
                principalTable: "Workouts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_Exercises_ExerciseId",
                table: "WorkoutResults",
                column: "ExerciseId",
                principalTable: "Exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_Workouts_WorkoutId",
                table: "WorkoutResults",
                column: "WorkoutId",
                principalTable: "Workouts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Workouts_WorkoutPrograms_WorkoutProgramId",
                table: "Workouts",
                column: "WorkoutProgramId",
                principalTable: "WorkoutPrograms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
