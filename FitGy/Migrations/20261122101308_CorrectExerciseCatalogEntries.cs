using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class CorrectExerciseCatalogEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Exercises"
                SET "ExecutionTechnique" = 'Встаньте прямо, держа гантели по бокам ладонями вперёд. Согните руки в локтях, не поднимая плечи и не раскачивая корпус. Плавно опустите гантели и повторите.'
                WHERE replace("Name", 'ё', 'е') = 'Подъем гантелей на бицепс'
                  AND "ExecutionTechnique" LIKE '%Возьмите штангу хватом снизу%';

                UPDATE "Exercises"
                SET "ExecutionTechnique" = 'Лягте животом на опору так, чтобы таз был у её края, а ноги свободно свисали. Удерживайтесь руками за рукояти. Поднимите ноги за счёт движения в тазобедренных суставах до линии корпуса и плавно опустите.'
                WHERE "Name" = 'Обратная гиперэкстензия'
                  AND "ExecutionTechnique" LIKE '%закрепив ноги под валиками%';

                INSERT INTO "ExerciseEquipments" ("ExerciseId", "EquipmentId")
                SELECT e."Id", q."Id" FROM "Exercises" e CROSS JOIN "Equipment" q
                WHERE e."Name" IN ('Тяга гантели одной рукой', 'Тяга гантели к поясу одной рукой')
                  AND e."ExecutionTechnique" LIKE '%скамь%'
                  AND q."Name" = 'Тренировочная скамья'
                ON CONFLICT DO NOTHING;

                WITH deltoid AS (
                    SELECT m."Id" FROM "Muscles" m
                    JOIN "MuscleGroups" g ON g."Id" = m."MuscleGroupId"
                    WHERE m."Name" = 'Дельтовидная мышца' AND g."Name" = 'Плечи'
                ), corrected AS (
                    INSERT INTO "ExerciseMuscles" ("ExerciseId", "MuscleId", "IsPrimary")
                    SELECT e."Id", d."Id", true FROM "Exercises" e CROSS JOIN deltoid d
                    WHERE e."Name" = 'Разведение рук с гантелями в наклоне'
                      AND e."ExecutionTechnique" LIKE '%разводите руки в стороны до уровня плеч%'
                    ON CONFLICT ("ExerciseId", "MuscleId") DO UPDATE SET "IsPrimary" = true
                    RETURNING "ExerciseId"
                )
                UPDATE "ExerciseMuscles" link SET "IsPrimary" = false
                FROM "Muscles" m
                WHERE link."ExerciseId" IN (SELECT "ExerciseId" FROM corrected)
                  AND link."MuscleId" = m."Id" AND m."Name" = 'Широчайшая мышца спины';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Структура не меняется. При откате не возвращаем ошибочную технику.
        }
    }
}
