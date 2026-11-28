using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddBodyMeasurements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BodyMeasurements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    ChestCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    WaistCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    HipsCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    BicepsCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    ThighCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    NeckCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BodyMeasurements", x => x.Id);
                    table.CheckConstraint("CK_BodyMeasurements_Biceps", "\"BicepsCm\" IS NULL OR \"BicepsCm\" BETWEEN 10 AND 100");
                    table.CheckConstraint("CK_BodyMeasurements_Chest", "\"ChestCm\" IS NULL OR \"ChestCm\" BETWEEN 20 AND 250");
                    table.CheckConstraint("CK_BodyMeasurements_Hips", "\"HipsCm\" IS NULL OR \"HipsCm\" BETWEEN 20 AND 300");
                    table.CheckConstraint("CK_BodyMeasurements_Neck", "\"NeckCm\" IS NULL OR \"NeckCm\" BETWEEN 10 AND 100");
                    table.CheckConstraint("CK_BodyMeasurements_Thigh", "\"ThighCm\" IS NULL OR \"ThighCm\" BETWEEN 10 AND 150");
                    table.CheckConstraint("CK_BodyMeasurements_Waist", "\"WaistCm\" IS NULL OR \"WaistCm\" BETWEEN 20 AND 250");
                    table.CheckConstraint("CK_BodyMeasurements_Weight", "\"WeightKg\" IS NULL OR \"WeightKg\" BETWEEN 20 AND 500");
                    table.ForeignKey(
                        name: "FK_BodyMeasurements_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BodyMeasurements_UserId_Date",
                table: "BodyMeasurements",
                columns: new[] { "UserId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BodyMeasurements");
        }
    }
}
