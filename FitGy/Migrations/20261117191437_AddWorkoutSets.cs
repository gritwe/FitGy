using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutSets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkoutSets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorkoutResultId = table.Column<int>(type: "integer", nullable: false),
                    SetNumber = table.Column<int>(type: "integer", nullable: false),
                    Repetitions = table.Column<int>(type: "integer", nullable: false),
                    Weight = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: true),
                    IsCompleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkoutSets", x => x.Id);
                    table.CheckConstraint("CK_WorkoutSets_Duration", "\"DurationSeconds\" IS NULL OR \"DurationSeconds\" >= 0");
                    table.CheckConstraint("CK_WorkoutSets_Repetitions", "\"Repetitions\" >= 0");
                    table.CheckConstraint("CK_WorkoutSets_SetNumber", "\"SetNumber\" > 0");
                    table.CheckConstraint("CK_WorkoutSets_Weight", "\"Weight\" IS NULL OR \"Weight\" >= 0");
                    table.ForeignKey(
                        name: "FK_WorkoutSets_WorkoutResults_WorkoutResultId",
                        column: x => x.WorkoutResultId,
                        principalTable: "WorkoutResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutSets_WorkoutResultId_SetNumber",
                table: "WorkoutSets",
                columns: new[] { "WorkoutResultId", "SetNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkoutSets");
        }
    }
}
