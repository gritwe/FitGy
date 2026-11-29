using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRecipeNutritionCalculation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecipeNutritionCalculations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecipeNutritionCalculations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CalculatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CalculatedIngredients = table.Column<int>(type: "integer", nullable: false),
                    Calories = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    Carbohydrates = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    Fats = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    IsStale = table.Column<bool>(type: "boolean", nullable: false),
                    MissingIngredientsJson = table.Column<string>(type: "text", nullable: true),
                    Proteins = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    ReceptId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TotalIngredients = table.Column<int>(type: "integer", nullable: false)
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

            migrationBuilder.CreateIndex(
                name: "IX_RecipeNutritionCalculations_ReceptId",
                table: "RecipeNutritionCalculations",
                column: "ReceptId",
                unique: true);
        }
    }
}
