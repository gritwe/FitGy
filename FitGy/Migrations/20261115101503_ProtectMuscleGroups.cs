using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class ProtectMuscleGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Muscles_MuscleGroups_MuscleGroupId",
                table: "Muscles");

            migrationBuilder.AddForeignKey(
                name: "FK_Muscles_MuscleGroups_MuscleGroupId",
                table: "Muscles",
                column: "MuscleGroupId",
                principalTable: "MuscleGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Muscles_MuscleGroups_MuscleGroupId",
                table: "Muscles");

            migrationBuilder.AddForeignKey(
                name: "FK_Muscles_MuscleGroups_MuscleGroupId",
                table: "Muscles",
                column: "MuscleGroupId",
                principalTable: "MuscleGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
