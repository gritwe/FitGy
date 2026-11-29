using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class RenameNutritionCalculatedTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CalculatedAtUtc",
                table: "NutritionSettings",
                newName: "CalculatedTime");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CalculatedTime",
                table: "NutritionSettings",
                newName: "CalculatedAtUtc");
        }
    }
}
