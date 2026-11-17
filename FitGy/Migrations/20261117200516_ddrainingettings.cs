using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class ddrainingettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrainingSettings",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Goal = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FitnessLevel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DaysPerWeek = table.Column<int>(type: "integer", nullable: false),
                    SessionDurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    TrainingDays = table.Column<int[]>(type: "integer[]", nullable: false),
                    EquipmentIds = table.Column<int[]>(type: "integer[]", nullable: false),
                    Restrictions = table.Column<string[]>(type: "text[]", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSettings", x => x.UserId);
                    table.CheckConstraint("CK_TrainingSettings_DaysPerWeek", "\"DaysPerWeek\" BETWEEN 1 AND 7");
                    table.CheckConstraint("CK_TrainingSettings_SessionDuration", "\"SessionDurationMinutes\" BETWEEN 15 AND 180");
                    table.ForeignKey(
                        name: "FK_TrainingSettings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrainingSettings");
        }
    }
}
