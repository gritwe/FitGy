using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainingLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TrainingLocation",
                table: "TrainingSettings",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TrainingSettings_TrainingLocation",
                table: "TrainingSettings",
                sql: "\"TrainingLocation\" IN ('home', 'gym')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TrainingSettings_TrainingLocation",
                table: "TrainingSettings");

            migrationBuilder.DropColumn(
                name: "TrainingLocation",
                table: "TrainingSettings");
        }
    }
}
