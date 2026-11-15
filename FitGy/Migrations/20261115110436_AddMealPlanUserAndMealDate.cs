using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddMealPlanUserAndMealDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "Date",
                table: "Meals",
                type: "date",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Meals" AS m
                SET "Date" = p."StartDate"
                FROM "MealPlans" AS p
                WHERE m."MealPlanId" = p."Id";
                """);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "Date",
                table: "Meals",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "MealPlans",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MealPlans_UserId",
                table: "MealPlans",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_MealPlans_AspNetUsers_UserId",
                table: "MealPlans",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MealPlans_AspNetUsers_UserId",
                table: "MealPlans");

            migrationBuilder.DropIndex(
                name: "IX_MealPlans_UserId",
                table: "MealPlans");

            migrationBuilder.DropColumn(
                name: "Date",
                table: "Meals");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "MealPlans");
        }
    }
}
