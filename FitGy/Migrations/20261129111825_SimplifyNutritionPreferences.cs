using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyNutritionPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PresentAllergens",
                table: "RecipePlanningReviews");

            migrationBuilder.DropColumn(
                name: "VerifiedAbsentAllergens",
                table: "RecipePlanningReviews");

            migrationBuilder.DropColumn(
                name: "VerifiedRestrictions",
                table: "RecipePlanningReviews");

            migrationBuilder.DropColumn(
                name: "Preferences",
                table: "ProfileUsers");

            migrationBuilder.DropColumn(
                name: "Restrictions",
                table: "ProfileUsers");

            migrationBuilder.DropColumn(
                name: "Allergens",
                table: "NutritionSettings");

            migrationBuilder.DropColumn(
                name: "Preferences",
                table: "NutritionSettings");

            migrationBuilder.DropColumn(
                name: "Restrictions",
                table: "NutritionSettings");

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'RecipeIngredients'
                        AND column_name = 'OriginalName'
                        AND table_schema = current_schema()
                    ) THEN
                        ALTER TABLE "RecipeIngredients"
                        RENAME COLUMN "OriginalName" TO "Name";
                    END IF;
                END $$;
                """);

            migrationBuilder.AddColumn<int[]>(
                name: "PreferredProductIds",
                table: "NutritionSettings",
                type: "integer[]",
                nullable: false,
                defaultValue: new int[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PreferredProductIds",
                table: "NutritionSettings");

            migrationBuilder.RenameColumn(
                name: "Name",
                table: "RecipeIngredients",
                newName: "OriginalName");

            migrationBuilder.AddColumn<string[]>(
                name: "PresentAllergens",
                table: "RecipePlanningReviews",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string[]>(
                name: "VerifiedAbsentAllergens",
                table: "RecipePlanningReviews",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string[]>(
                name: "VerifiedRestrictions",
                table: "RecipePlanningReviews",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string>(
                name: "Preferences",
                table: "ProfileUsers",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Restrictions",
                table: "ProfileUsers",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string[]>(
                name: "Allergens",
                table: "NutritionSettings",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string[]>(
                name: "Preferences",
                table: "NutritionSettings",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string[]>(
                name: "Restrictions",
                table: "NutritionSettings",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);
        }
    }
}
