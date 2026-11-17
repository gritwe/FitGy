using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutCompletionMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompletionMode",
                table: "WorkoutSessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSessions_CompletionMode",
                table: "WorkoutSessions",
                sql: "\"CompletionMode\" IS NULL OR (\"Status\" = 'Completed' AND \"CompletionMode\" IN ('Quick', 'Detailed'))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSessions_CompletionMode",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "CompletionMode",
                table: "WorkoutSessions");
        }
    }
}
