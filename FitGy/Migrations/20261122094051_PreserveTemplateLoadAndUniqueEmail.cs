using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class PreserveTemplateLoadAndUniqueEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Exercises" SET "Status" = 'active'
                WHERE trim("Status") IN ('Активно', 'активно', 'АКТИВНО');
                ALTER TABLE "PantryItems" DROP CONSTRAINT "FK_PantryItems_ProductFoods_ProductId";
                ALTER TABLE "PantryItems" ADD CONSTRAINT "FK_PantryItems_ProductFoods_ProductId"
                    FOREIGN KEY ("ProductId") REFERENCES "ProductFoods" ("Id") ON DELETE RESTRICT;
                """);
            migrationBuilder.DropIndex(
                name: "EmailIndex",
                table: "AspNetUsers");

            migrationBuilder.AddColumn<int>(
                name: "RepetitionsMax",
                table: "WorkoutTemplateExercises",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RepsInReserve",
                table: "WorkoutTemplateExercises",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutTemplateExercises_Range",
                table: "WorkoutTemplateExercises",
                sql: "(\"RepetitionsMax\" IS NULL OR \"RepetitionsMax\" BETWEEN \"Repetitions\" AND 1000) AND (\"RepsInReserve\" IS NULL OR \"RepsInReserve\" BETWEEN 0 AND 20)");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "PantryItems" DROP CONSTRAINT "FK_PantryItems_ProductFoods_ProductId";
                ALTER TABLE "PantryItems" ADD CONSTRAINT "FK_PantryItems_ProductFoods_ProductId"
                    FOREIGN KEY ("ProductId") REFERENCES "ProductFoods" ("Id") ON DELETE CASCADE;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutTemplateExercises_Range",
                table: "WorkoutTemplateExercises");

            migrationBuilder.DropIndex(
                name: "EmailIndex",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "RepetitionsMax",
                table: "WorkoutTemplateExercises");

            migrationBuilder.DropColumn(
                name: "RepsInReserve",
                table: "WorkoutTemplateExercises");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");
        }
    }
}
