
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    public partial class AddWorkoutProgramOwner : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Добавляем временно необязательный UserId
            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "WorkoutPrograms",
                type: "text",
                nullable: true);

            // 2. Назначаем владельца существующей программе
            migrationBuilder.Sql("""
                UPDATE "WorkoutPrograms"
                SET "UserId" =
                    'e6f8bf49-208b-4808-9f37-2f2600348351'
                WHERE "Id" = 1;
                """);

            // 3. Проверяем, что все программы имеют владельца
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM "WorkoutPrograms"
                        WHERE "UserId" IS NULL
                    ) THEN
                        RAISE EXCEPTION
                            'Обнаружены тренировочные программы без владельца';
                    END IF;
                END $$;
                """);

            // 4. Делаем UserId обязательным
            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "WorkoutPrograms",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            // 5. Создаём индекс
            migrationBuilder.CreateIndex(
                name: "IX_WorkoutPrograms_UserId",
                table: "WorkoutPrograms",
                column: "UserId");

            // 6. Создаём внешний ключ к AspNetUsers
            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutPrograms_AspNetUsers_UserId",
                table: "WorkoutPrograms",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutPrograms_AspNetUsers_UserId",
                table: "WorkoutPrograms");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutPrograms_UserId",
                table: "WorkoutPrograms");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "WorkoutPrograms");
        }
    }
}
