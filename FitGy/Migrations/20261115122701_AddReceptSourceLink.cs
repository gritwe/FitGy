
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    public partial class AddReceptSourceLink : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SourceLink",
                table: "Recepts",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Recepts_SourceLink",
                table: "Recepts",
                column: "SourceLink",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Recepts_SourceLink",
                table: "Recepts");

            migrationBuilder.DropColumn(
                name: "SourceLink",
                table: "Recepts");
        }
    }
}
