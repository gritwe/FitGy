using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations;

public partial class AddExcludedExerciseIds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int[]>(
            name: "ExcludedExerciseIds",
            table: "TrainingSettings",
            type: "integer[]",
            nullable: false,
            defaultValue: Array.Empty<int>());

        migrationBuilder.Sql("""
            WITH exercise_names AS (
                SELECT "Id", translate(lower(btrim("Name")),
                    'АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯё',
                    'абвгдеежзийклмнопрстуфхцчшщъыьэюяе') AS name
                FROM "Exercises"
            ),
            matched AS (
                SELECT settings."UserId", entry.number, exercise."Id"
                FROM "TrainingSettings" AS settings
                CROSS JOIN LATERAL unnest(settings."Restrictions") WITH ORDINALITY AS entry(value, number)
                CROSS JOIN LATERAL (VALUES (translate(lower(btrim(entry.value)),
                    'АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯё',
                    'абвгдеежзийклмнопрстуфхцчшщъыьэюяе'))) AS cleaned(value)
                JOIN exercise_names AS exercise
                    ON starts_with(cleaned.value, 'исключить:')
                    AND exercise.name = btrim(substring(cleaned.value from char_length('исключить:') + 1))
            )
            UPDATE "TrainingSettings" AS settings
            SET "ExcludedExerciseIds" = ARRAY(
                    SELECT DISTINCT matched."Id"
                    FROM matched
                    WHERE matched."UserId" = settings."UserId"
                    ORDER BY matched."Id"
                ),
                "Restrictions" = ARRAY(
                    SELECT entry.value
                    FROM unnest(settings."Restrictions") WITH ORDINALITY AS entry(value, number)
                    WHERE NOT EXISTS (
                        SELECT 1 FROM matched
                        WHERE matched."UserId" = settings."UserId" AND matched.number = entry.number
                    )
                    ORDER BY entry.number
                )
            WHERE EXISTS (SELECT 1 FROM matched WHERE matched."UserId" = settings."UserId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE "TrainingSettings" AS settings
            SET "Restrictions" = settings."Restrictions" || ARRAY(
                SELECT DISTINCT 'Исключить: ' || exercise."Name"
                FROM "Exercises" AS exercise
                WHERE exercise."Id" = ANY(settings."ExcludedExerciseIds")
                ORDER BY 1
            )
            WHERE cardinality(settings."ExcludedExerciseIds") > 0;
            """);

        migrationBuilder.DropColumn(
            name: "ExcludedExerciseIds",
            table: "TrainingSettings");
    }
}
