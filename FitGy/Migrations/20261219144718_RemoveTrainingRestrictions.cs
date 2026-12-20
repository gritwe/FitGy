using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class RemoveTrainingRestrictions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Restrictions",
                table: "TrainingSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "Restrictions",
                table: "TrainingSettings",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);
        }
    }
}
