using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalNutritionSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TrainingGoal",
                table: "ProfileUsers",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NutritionSettings",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Goal = table.Column<string>(type: "text", nullable: false),
                    ActivityLevel = table.Column<string>(type: "text", nullable: false),
                    Preferences = table.Column<string[]>(type: "text[]", nullable: false),
                    ExcludedProductIds = table.Column<int[]>(type: "integer[]", nullable: false),
                    Allergens = table.Column<string[]>(type: "text[]", nullable: false),
                    Restrictions = table.Column<string[]>(type: "text[]", nullable: false),
                    DailyCalories = table.Column<int>(type: "integer", nullable: false),
                    Proteins = table.Column<decimal>(type: "numeric", nullable: false),
                    Fats = table.Column<decimal>(type: "numeric", nullable: false),
                    Carbohydrates = table.Column<decimal>(type: "numeric", nullable: false),
                    CalculatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NutritionSettings", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_NutritionSettings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NutritionSettings");

            migrationBuilder.DropColumn(
                name: "TrainingGoal",
                table: "ProfileUsers");
        }
    }
}
