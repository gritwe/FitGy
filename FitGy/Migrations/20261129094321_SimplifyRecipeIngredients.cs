using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    public partial class SimplifyRecipeIngredients : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT i."ReceptId"
                        FROM "RecipeIngredients" i JOIN "RecipePlanningReviews" r USING ("ReceptId")
                        GROUP BY i."ReceptId"
                        HAVING array_agg(i."Id" ORDER BY i."Id") <>
                            array_agg(i."Id" ORDER BY i."SortOrder", i."Id")
                    ) THEN
                        RAISE EXCEPTION 'Ingredient ordering differs for reviewed recipes. Preserve their review fingerprints before migrating.';
                    END IF;
                END $$;

                CREATE TABLE "RecipeIngredientLegacyValues" (
                    "Id" integer PRIMARY KEY,
                    "Name" text,
                    "OriginalUnit" text,
                    "SortOrder" integer NOT NULL
                );
                INSERT INTO "RecipeIngredientLegacyValues" ("Id", "Name", "OriginalUnit", "SortOrder")
                SELECT "Id", "Name", "OriginalUnit", "SortOrder" FROM "RecipeIngredients";
                """);

            migrationBuilder.DropColumn(
                name: "Name",
                table: "RecipeIngredients");

            migrationBuilder.DropColumn(
                name: "OriginalUnit",
                table: "RecipeIngredients");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "RecipeIngredients");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "RecipeIngredients",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalUnit",
                table: "RecipeIngredients",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "RecipeIngredients",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                UPDATE "RecipeIngredients" ingredient
                SET "Name" = legacy."Name", "OriginalUnit" = legacy."OriginalUnit", "SortOrder" = legacy."SortOrder"
                FROM "RecipeIngredientLegacyValues" legacy
                WHERE ingredient."Id" = legacy."Id";
                DROP TABLE "RecipeIngredientLegacyValues";
                """);
        }
    }
}
