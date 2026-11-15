using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeIngredientsAndMealItemRecipe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "ProductFoodId",
                table: "MealItems",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "ReceptId",
                table: "MealItems",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecipeIngredients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OriginalName = table.Column<string>(type: "text", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric", nullable: true),
                    Unit = table.Column<string>(type: "text", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    ReceptId = table.Column<int>(type: "integer", nullable: false),
                    ProductFoodId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecipeIngredients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecipeIngredients_ProductFoods_ProductFoodId",
                        column: x => x.ProductFoodId,
                        principalTable: "ProductFoods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecipeIngredients_Recepts_ReceptId",
                        column: x => x.ReceptId,
                        principalTable: "Recepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MealItems_ReceptId",
                table: "MealItems",
                column: "ReceptId");

            migrationBuilder.CreateIndex(
                name: "IX_RecipeIngredients_ProductFoodId",
                table: "RecipeIngredients",
                column: "ProductFoodId");

            migrationBuilder.CreateIndex(
                name: "IX_RecipeIngredients_ReceptId",
                table: "RecipeIngredients",
                column: "ReceptId");

            migrationBuilder.AddForeignKey(
                name: "FK_MealItems_Recepts_ReceptId",
                table: "MealItems",
                column: "ReceptId",
                principalTable: "Recepts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                ALTER TABLE "MealItems"
                ADD CONSTRAINT "CK_MealItems_ExactlyOneSource"
                CHECK (
                    ("ProductFoodId" IS NOT NULL AND "ReceptId" IS NULL)
                    OR
                    ("ProductFoodId" IS NULL AND "ReceptId" IS NOT NULL)
                );
                """);
                    }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
            ALTER TABLE "MealItems"
            DROP CONSTRAINT "CK_MealItems_ExactlyOneSource";
            """);

            migrationBuilder.DropForeignKey(
                name: "FK_MealItems_Recepts_ReceptId",
                table: "MealItems");

            migrationBuilder.DropTable(
                name: "RecipeIngredients");

            migrationBuilder.DropIndex(
                name: "IX_MealItems_ReceptId",
                table: "MealItems");

            migrationBuilder.DropColumn(
                name: "ReceptId",
                table: "MealItems");

            migrationBuilder.AlterColumn<int>(
                name: "ProductFoodId",
                table: "MealItems",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
