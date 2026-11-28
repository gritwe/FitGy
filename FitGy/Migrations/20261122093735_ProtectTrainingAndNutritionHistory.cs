using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class ProtectTrainingAndNutritionHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_WorkoutSessions_WorkoutSessionId",
                table: "WorkoutResults");

            migrationBuilder.DropIndex(
                name: "IX_Workouts_WorkoutProgramId",
                table: "Workouts");

            migrationBuilder.DropIndex(
                name: "IX_PlanWorkouts_WorkoutId_Order",
                table: "PlanWorkouts");

            migrationBuilder.DropIndex(
                name: "IX_Meals_MealPlanId",
                table: "Meals");

            migrationBuilder.DropIndex(
                name: "IX_MealPlans_UserId",
                table: "MealPlans");

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "WorkoutPrograms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "GenerationKey",
                table: "MealPlans",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                WITH positions AS (
                    SELECT "Id", row_number() OVER (
                        PARTITION BY "WorkoutId" ORDER BY "Order", "Id") AS position
                    FROM "PlanWorkouts"
                    WHERE "WorkoutId" IN (
                        SELECT "WorkoutId" FROM "PlanWorkouts"
                        GROUP BY "WorkoutId"
                        HAVING min("Order") <= 0 OR count(*) <> count(DISTINCT "Order")
                    )
                )
                UPDATE "PlanWorkouts" p SET "Order" = positions.position
                FROM positions WHERE p."Id" = positions."Id";

                WITH meals AS (
                    SELECT m."Id", m."ConsumptionStatus", m."MarkedAtUtc",
                           NOT EXISTS (SELECT 1 FROM "MealItems" i WHERE i."MealId" = m."Id") AS empty,
                           row_number() OVER (
                               PARTITION BY m."MealPlanId", m."Date", m."MealType", m."Time"
                               ORDER BY (m."ConsumptionStatus" <> 'planned' OR EXISTS (
                                   SELECT 1 FROM "MealItems" i WHERE i."MealId" = m."Id")) DESC, m."Id"
                           ) AS position
                    FROM "Meals" m
                )
                DELETE FROM "Meals" m USING meals
                WHERE m."Id" = meals."Id" AND meals.position > 1 AND meals.empty
                    AND meals."ConsumptionStatus" = 'planned' AND meals."MarkedAtUtc" IS NULL;

                UPDATE "WorkoutPrograms" older SET "IsArchived" = true
                WHERE EXISTS (
                    SELECT 1 FROM "WorkoutPrograms" newer
                    WHERE newer."UserId" = older."UserId"
                      AND (newer."StartDate", newer."Id") > (older."StartDate", older."Id")
                      AND newer."StartDate" <= older."EndDate"
                      AND newer."EndDate" >= older."StartDate"
                );
                CREATE EXTENSION IF NOT EXISTS btree_gist;
                ALTER TABLE "WorkoutPrograms" ADD CONSTRAINT "EX_WorkoutPrograms_ActivePeriod"
                    EXCLUDE USING gist ("UserId" WITH =, daterange("StartDate", "EndDate", '[]') WITH &&)
                    WHERE (NOT "IsArchived");
                """);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_WorkoutSessions_Id_WorkoutId",
                table: "WorkoutSessions",
                columns: new[] { "Id", "WorkoutId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSets_RIR",
                table: "WorkoutSets",
                sql: "\"RepsInReserve\" BETWEEN 0 AND 20");

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_WorkoutProgramId_Date",
                table: "Workouts",
                columns: new[] { "WorkoutProgramId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutResults_WorkoutSessionId_WorkoutId",
                table: "WorkoutResults",
                columns: new[] { "WorkoutSessionId", "WorkoutId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutPrograms_Period",
                table: "WorkoutPrograms",
                sql: "\"StartDate\" <= \"EndDate\"");

            migrationBuilder.CreateIndex(
                name: "IX_PlanWorkouts_WorkoutId_ExerciseId",
                table: "PlanWorkouts",
                columns: new[] { "WorkoutId", "ExerciseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanWorkouts_WorkoutId_Order",
                table: "PlanWorkouts",
                columns: new[] { "WorkoutId", "Order" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanWorkouts_Load",
                table: "PlanWorkouts",
                sql: "\"Sets\" BETWEEN 1 AND 20 AND \"Repetitions\" BETWEEN 0 AND 1000\r\nAND \"RestSeconds\" BETWEEN 0 AND 3600 AND (\"Weight\" IS NULL OR \"Weight\" >= 0)\r\nAND (\"RepetitionsMax\" IS NULL OR \"RepetitionsMax\" BETWEEN \"Repetitions\" AND 1000)\r\nAND (\"RepsInReserve\" IS NULL OR \"RepsInReserve\" BETWEEN 0 AND 20)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanWorkouts_Order",
                table: "PlanWorkouts",
                sql: "\"Order\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Meals_MealPlanId_Date_MealType_Time",
                table: "Meals",
                columns: new[] { "MealPlanId", "Date", "MealType", "Time" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MealPlans_UserId_GenerationKey",
                table: "MealPlans",
                columns: new[] { "UserId", "GenerationKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_WorkoutSessions_WorkoutSessionId_WorkoutId",
                table: "WorkoutResults",
                columns: new[] { "WorkoutSessionId", "WorkoutId" },
                principalTable: "WorkoutSessions",
                principalColumns: new[] { "Id", "WorkoutId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "WorkoutPrograms" DROP CONSTRAINT "EX_WorkoutPrograms_ActivePeriod";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutResults_WorkoutSessions_WorkoutSessionId_WorkoutId",
                table: "WorkoutResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSets_RIR",
                table: "WorkoutSets");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_WorkoutSessions_Id_WorkoutId",
                table: "WorkoutSessions");

            migrationBuilder.DropIndex(
                name: "IX_Workouts_WorkoutProgramId_Date",
                table: "Workouts");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutResults_WorkoutSessionId_WorkoutId",
                table: "WorkoutResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutPrograms_Period",
                table: "WorkoutPrograms");

            migrationBuilder.DropIndex(
                name: "IX_PlanWorkouts_WorkoutId_ExerciseId",
                table: "PlanWorkouts");

            migrationBuilder.DropIndex(
                name: "IX_PlanWorkouts_WorkoutId_Order",
                table: "PlanWorkouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanWorkouts_Load",
                table: "PlanWorkouts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanWorkouts_Order",
                table: "PlanWorkouts");

            migrationBuilder.DropIndex(
                name: "IX_Meals_MealPlanId_Date_MealType_Time",
                table: "Meals");

            migrationBuilder.DropIndex(
                name: "IX_MealPlans_UserId_GenerationKey",
                table: "MealPlans");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "WorkoutPrograms");

            migrationBuilder.DropColumn(
                name: "GenerationKey",
                table: "MealPlans");

            migrationBuilder.CreateIndex(
                name: "IX_Workouts_WorkoutProgramId",
                table: "Workouts",
                column: "WorkoutProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanWorkouts_WorkoutId_Order",
                table: "PlanWorkouts",
                columns: new[] { "WorkoutId", "Order" });

            migrationBuilder.CreateIndex(
                name: "IX_Meals_MealPlanId",
                table: "Meals",
                column: "MealPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlans_UserId",
                table: "MealPlans",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutResults_WorkoutSessions_WorkoutSessionId",
                table: "WorkoutResults",
                column: "WorkoutSessionId",
                principalTable: "WorkoutSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
