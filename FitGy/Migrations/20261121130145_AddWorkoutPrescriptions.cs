using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutPrescriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RepsInReserve",
                table: "WorkoutSets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRecovery",
                table: "Workouts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "Workouts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RepetitionsMax",
                table: "PlanWorkouts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RepsInReserve",
                table: "PlanWorkouts",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RepsInReserve",
                table: "WorkoutSets");

            migrationBuilder.DropColumn(
                name: "IsRecovery",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "RepetitionsMax",
                table: "PlanWorkouts");

            migrationBuilder.DropColumn(
                name: "RepsInReserve",
                table: "PlanWorkouts");
        }
    }
}
