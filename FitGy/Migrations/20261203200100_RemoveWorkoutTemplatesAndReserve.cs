using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class RemoveWorkoutTemplatesAndReserve : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkoutTemplateExercises");

            migrationBuilder.DropTable(
                name: "WorkoutTemplates");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSets_RIR",
                table: "WorkoutSets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanWorkouts_Load",
                table: "PlanWorkouts");

            migrationBuilder.DropColumn(
                name: "RepsInReserve",
                table: "WorkoutSets");

            migrationBuilder.DropColumn(
                name: "IsRecovery",
                table: "Workouts");

            migrationBuilder.DropColumn(
                name: "RepsInReserve",
                table: "PlanWorkouts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanWorkouts_Load",
                table: "PlanWorkouts",
                sql: "\"Sets\" BETWEEN 1 AND 20 AND \"Repetitions\" BETWEEN 0 AND 1000\r\nAND \"RestSeconds\" BETWEEN 0 AND 3600 AND (\"Weight\" IS NULL OR \"Weight\" >= 0)\r\nAND (\"RepetitionsMax\" IS NULL OR \"RepetitionsMax\" BETWEEN \"Repetitions\" AND 1000)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanWorkouts_Load",
                table: "PlanWorkouts");

            migrationBuilder.AddColumn<int>(
                name: "RepsInReserve",
                table: "WorkoutSets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRecovery",
                table: "Workouts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "RepsInReserve",
                table: "PlanWorkouts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkoutTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Goal = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkoutTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkoutTemplates_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkoutTemplateExercises",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExerciseId = table.Column<int>(type: "integer", nullable: false),
                    IsWarmup = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Repetitions = table.Column<int>(type: "integer", nullable: false),
                    RepetitionsMax = table.Column<int>(type: "integer", nullable: true),
                    RepsInReserve = table.Column<int>(type: "integer", nullable: true),
                    RestSeconds = table.Column<int>(type: "integer", nullable: false),
                    Sets = table.Column<int>(type: "integer", nullable: false),
                    Weight = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    WorkoutTemplateId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkoutTemplateExercises", x => x.Id);
                    table.CheckConstraint("CK_WorkoutTemplateExercises_Range", "(\"RepetitionsMax\" IS NULL OR \"RepetitionsMax\" BETWEEN \"Repetitions\" AND 1000) AND (\"RepsInReserve\" IS NULL OR \"RepsInReserve\" BETWEEN 0 AND 20)");
                    table.CheckConstraint("CK_WorkoutTemplateExercises_Repetitions", "\"Repetitions\" BETWEEN 0 AND 1000");
                    table.CheckConstraint("CK_WorkoutTemplateExercises_Rest", "\"RestSeconds\" BETWEEN 0 AND 3600");
                    table.CheckConstraint("CK_WorkoutTemplateExercises_Sets", "\"Sets\" BETWEEN 1 AND 20");
                    table.CheckConstraint("CK_WorkoutTemplateExercises_Weight", "\"Weight\" IS NULL OR \"Weight\" >= 0");
                    table.ForeignKey(
                        name: "FK_WorkoutTemplateExercises_Exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkoutTemplateExercises_WorkoutTemplates_WorkoutTemplateId",
                        column: x => x.WorkoutTemplateId,
                        principalTable: "WorkoutTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSets_RIR",
                table: "WorkoutSets",
                sql: "\"RepsInReserve\" BETWEEN 0 AND 20");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanWorkouts_Load",
                table: "PlanWorkouts",
                sql: "\"Sets\" BETWEEN 1 AND 20 AND \"Repetitions\" BETWEEN 0 AND 1000\r\nAND \"RestSeconds\" BETWEEN 0 AND 3600 AND (\"Weight\" IS NULL OR \"Weight\" >= 0)\r\nAND (\"RepetitionsMax\" IS NULL OR \"RepetitionsMax\" BETWEEN \"Repetitions\" AND 1000)\r\nAND (\"RepsInReserve\" IS NULL OR \"RepsInReserve\" BETWEEN 0 AND 20)");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutTemplateExercises_ExerciseId",
                table: "WorkoutTemplateExercises",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutTemplateExercises_WorkoutTemplateId_ExerciseId",
                table: "WorkoutTemplateExercises",
                columns: new[] { "WorkoutTemplateId", "ExerciseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutTemplateExercises_WorkoutTemplateId_Order",
                table: "WorkoutTemplateExercises",
                columns: new[] { "WorkoutTemplateId", "Order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutTemplates_UserId_CreatedAtUtc",
                table: "WorkoutTemplates",
                columns: new[] { "UserId", "CreatedAtUtc" });
        }
    }
}
