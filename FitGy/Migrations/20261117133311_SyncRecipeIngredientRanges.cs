
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    public partial class SyncRecipeIngredientRanges : Migration
    {

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        ALTER TABLE public."RecipeIngredients"
        ADD COLUMN IF NOT EXISTS "OriginalUnit" text;
        """);

            migrationBuilder.Sql("""
        ALTER TABLE public."RecipeIngredients"
        ADD COLUMN IF NOT EXISTS "QuantityMax" numeric;
        """);
        }

    }
}
