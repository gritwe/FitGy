using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    public partial class StoreMealItemIngredients : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MealItemIngredients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MealItemId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    GramsPerPortion = table.Column<decimal>(type: "numeric", nullable: false),
                    CaloriesPer100Grams = table.Column<decimal>(type: "numeric", nullable: true),
                    ProteinsPer100Grams = table.Column<decimal>(type: "numeric", nullable: true),
                    FatsPer100Grams = table.Column<decimal>(type: "numeric", nullable: true),
                    CarbohydratesPer100Grams = table.Column<decimal>(type: "numeric", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MealItemIngredients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MealItemIngredients_MealItems_MealItemId",
                        column: x => x.MealItemId,
                        principalTable: "MealItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO "MealItemIngredients"
                    ("MealItemId", "Position", "ProductId", "Name", "GramsPerPortion",
                     "CaloriesPer100Grams", "ProteinsPer100Grams", "FatsPer100Grams", "CarbohydratesPer100Grams")
                SELECT item."Id", ingredient.ordinality - 1,
                       (ingredient.value ->> 'ProductId')::integer,
                       ingredient.value ->> 'Name',
                       (ingredient.value ->> 'GramsPerPortion')::numeric,
                       (ingredient.value -> 'NutritionPer100Grams' ->> 'Calories')::numeric,
                       (ingredient.value -> 'NutritionPer100Grams' ->> 'Proteins')::numeric,
                       (ingredient.value -> 'NutritionPer100Grams' ->> 'Fats')::numeric,
                       (ingredient.value -> 'NutritionPer100Grams' ->> 'Carbohydrates')::numeric
                FROM "MealItems" item
                CROSS JOIN LATERAL jsonb_array_elements(NULLIF(item."PlannedIngredientsJson"::jsonb, 'null'::jsonb))
                    WITH ORDINALITY AS ingredient(value, ordinality);
                """);

            migrationBuilder.DropColumn(
                name: "PlannedIngredientsJson",
                table: "MealItems");

            migrationBuilder.CreateIndex(
                name: "IX_MealItemIngredients_MealItemId",
                table: "MealItemIngredients",
                column: "MealItemId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PlannedIngredientsJson",
                table: "MealItems",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "MealItems" item
                SET "PlannedIngredientsJson" = snapshot.ingredients::text
                FROM (
                    SELECT "MealItemId", jsonb_agg(jsonb_build_object(
                        'ProductId', "ProductId",
                        'Name', "Name",
                        'GramsPerPortion', "GramsPerPortion",
                        'NutritionPer100Grams', CASE WHEN "CaloriesPer100Grams" IS NULL THEN NULL ELSE
                            jsonb_build_object('Calories', "CaloriesPer100Grams", 'Proteins', "ProteinsPer100Grams",
                                              'Fats', "FatsPer100Grams", 'Carbohydrates', "CarbohydratesPer100Grams")
                        END
                    ) ORDER BY "Position") AS ingredients
                    FROM "MealItemIngredients"
                    GROUP BY "MealItemId"
                ) snapshot
                WHERE snapshot."MealItemId" = item."Id";
                """);

            migrationBuilder.DropTable(
                name: "MealItemIngredients");
        }
    }
}
