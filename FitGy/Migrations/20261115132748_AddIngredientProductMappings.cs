using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddIngredientProductMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IngredientProductMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IngredientName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ProductFoodId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IngredientProductMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IngredientProductMappings_ProductFoods_ProductFoodId",
                        column: x => x.ProductFoodId,
                        principalTable: "ProductFoods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductMappings_IngredientName",
                table: "IngredientProductMappings",
                column: "IngredientName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IngredientProductMappings_ProductFoodId",
                table: "IngredientProductMappings",
                column: "ProductFoodId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IngredientProductMappings");
        }
    }
}
