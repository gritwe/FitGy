using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeNutritionCalculation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Servings",
                table: "Recepts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductUnitConversions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductFoodId = table.Column<int>(type: "integer", nullable: false),
                    Unit = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    GramsPerUnit = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductUnitConversions", x => x.Id);
                    table.CheckConstraint("CK_ProductUnitConversions_GramsPerUnit_Positive", "\"GramsPerUnit\" > 0");
                    table.ForeignKey(
                        name: "FK_ProductUnitConversions_ProductFoods_ProductFoodId",
                        column: x => x.ProductFoodId,
                        principalTable: "ProductFoods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecipeNutritionCalculations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReceptId = table.Column<int>(type: "integer", nullable: false),
                    Calories = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    Proteins = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    Fats = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    Carbohydrates = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    TotalIngredients = table.Column<int>(type: "integer", nullable: false),
                    CalculatedIngredients = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    MissingIngredientsJson = table.Column<string>(type: "text", nullable: true),
                    CalculatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsStale = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecipeNutritionCalculations", x => x.Id);
                    table.CheckConstraint("CK_RecipeNutritionCalculations_IngredientCounts", "\"TotalIngredients\" >= 0 AND \"CalculatedIngredients\" >= 0 AND \"CalculatedIngredients\" <= \"TotalIngredients\"");
                    table.CheckConstraint("CK_RecipeNutritionCalculations_Status", "\"Status\" IN ('Complete', 'Partial', 'Unavailable')");
                    table.ForeignKey(
                        name: "FK_RecipeNutritionCalculations_Recepts_ReceptId",
                        column: x => x.ReceptId,
                        principalTable: "Recepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Recepts_Servings_Positive",
                table: "Recepts",
                sql: "\"Servings\" IS NULL OR \"Servings\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_ProductUnitConversions_ProductFoodId_Unit",
                table: "ProductUnitConversions",
                columns: new[] { "ProductFoodId", "Unit" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecipeNutritionCalculations_ReceptId",
                table: "RecipeNutritionCalculations",
                column: "ReceptId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductUnitConversions");

            migrationBuilder.DropTable(
                name: "RecipeNutritionCalculations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Recepts_Servings_Positive",
                table: "Recepts");

            migrationBuilder.DropColumn(
                name: "Servings",
                table: "Recepts");
        }
    }
}
