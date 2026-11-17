using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddMealConsumptionStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConsumptionStatus",
                table: "Meals",
                type: "text",
                nullable: false,
                defaultValue: "planned");

            migrationBuilder.AddColumn<DateTime>(
                name: "MarkedAtUtc",
                table: "Meals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Meals_ConsumptionStatus",
                table: "Meals",
                sql: "\"ConsumptionStatus\" IN ('planned', 'eaten', 'skipped') AND ((\"ConsumptionStatus\" = 'planned' AND \"MarkedAtUtc\" IS NULL) OR (\"ConsumptionStatus\" <> 'planned' AND \"MarkedAtUtc\" IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Meals_ConsumptionStatus",
                table: "Meals");

            migrationBuilder.DropColumn(
                name: "ConsumptionStatus",
                table: "Meals");

            migrationBuilder.DropColumn(
                name: "MarkedAtUtc",
                table: "Meals");
        }
    }
}
