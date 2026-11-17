using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipePlanningReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecipePlanningReviews",
                columns: table => new
                {
                    ReceptId = table.Column<int>(type: "integer", nullable: false),
                    MealTypes = table.Column<string[]>(type: "text[]", nullable: false),
                    PresentAllergens = table.Column<string[]>(type: "text[]", nullable: false),
                    VerifiedAbsentAllergens = table.Column<string[]>(type: "text[]", nullable: false),
                    VerifiedRestrictions = table.Column<string[]>(type: "text[]", nullable: false),
                    CookedYieldGrams = table.Column<decimal>(type: "numeric", nullable: false),
                    Evidence = table.Column<string>(type: "text", nullable: false),
                    Fingerprint = table.Column<string>(type: "text", nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReviewedBy = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecipePlanningReviews", x => x.ReceptId);
                    table.CheckConstraint("CK_RecipePlanningReviews_PositiveYield", "\"CookedYieldGrams\" > 0");
                    table.ForeignKey(
                        name: "FK_RecipePlanningReviews_Recepts_ReceptId",
                        column: x => x.ReceptId,
                        principalTable: "Recepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecipePlanningReviews");
        }
    }
}
