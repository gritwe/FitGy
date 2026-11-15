using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    public partial class RemoveIngredientProductMappings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_IngredientProductMappings_ProductFoods_ProductFoodId",
                table: "IngredientProductMappings");

            migrationBuilder.RenameTable(
                name: "IngredientProductMappings",
                newName: "ArchivedIngredientProductMappings");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "ArchivedIngredientProductMappings",
                newName: "IngredientProductMappings");

            migrationBuilder.AddForeignKey(
                name: "FK_IngredientProductMappings_ProductFoods_ProductFoodId",
                table: "IngredientProductMappings",
                column: "ProductFoodId",
                principalTable: "ProductFoods",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
