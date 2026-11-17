using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddMealItemNutritionSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CaloriesPerPortion",
                table: "MealItems",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CarbohydratesPerPortion",
                table: "MealItems",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FatsPerPortion",
                table: "MealItems",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "GramsPerPortion",
                table: "MealItems",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlannedCookingMethod",
                table: "MealItems",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlannedIngredientsJson",
                table: "MealItems",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlannedRecipeName",
                table: "MealItems",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ProteinsPerPortion",
                table: "MealItems",
                type: "numeric",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CaloriesPerPortion",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "CarbohydratesPerPortion",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "FatsPerPortion",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "GramsPerPortion",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "PlannedCookingMethod",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "PlannedIngredientsJson",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "PlannedRecipeName",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "ProteinsPerPortion",
                table: "MealItems");
        }
    }
}
