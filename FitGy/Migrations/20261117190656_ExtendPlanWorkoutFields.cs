using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class ExtendPlanWorkoutFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanWorkouts_WorkoutId",
                table: "PlanWorkouts");

            migrationBuilder.AlterColumn<decimal>(
                name: "Weight",
                table: "PlanWorkouts",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(8,2)",
                oldPrecision: 8,
                oldScale: 2);

            migrationBuilder.AddColumn<bool>(
                name: "IsWarmup",
                table: "PlanWorkouts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "PlanWorkouts",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Order",
                table: "PlanWorkouts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RestSeconds",
                table: "PlanWorkouts",
                type: "integer",
                nullable: false,
                defaultValue: 90);

            migrationBuilder.CreateIndex(
                name: "IX_PlanWorkouts_WorkoutId_Order",
                table: "PlanWorkouts",
                columns: new[] { "WorkoutId", "Order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanWorkouts_WorkoutId_Order",
                table: "PlanWorkouts");

            migrationBuilder.DropColumn(
                name: "IsWarmup",
                table: "PlanWorkouts");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "PlanWorkouts");

            migrationBuilder.DropColumn(
                name: "Order",
                table: "PlanWorkouts");

            migrationBuilder.DropColumn(
                name: "RestSeconds",
                table: "PlanWorkouts");

            migrationBuilder.AlterColumn<decimal>(
                name: "Weight",
                table: "PlanWorkouts",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(8,2)",
                oldPrecision: 8,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanWorkouts_WorkoutId",
                table: "PlanWorkouts",
                column: "WorkoutId");
        }
    }
}
