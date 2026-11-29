using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyProductUnitConversion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsApproximate",
                table: "ProductUnitConversions");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "ProductUnitConversions");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "ProductUnitConversions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsApproximate",
                table: "ProductUnitConversions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "ProductUnitConversions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "ProductUnitConversions",
                type: "text",
                nullable: true);
        }
    }
}
