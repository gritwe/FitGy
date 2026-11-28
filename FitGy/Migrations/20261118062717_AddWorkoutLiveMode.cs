using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGy.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutLiveMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Feedback",
                table: "WorkoutSessions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PausedAtUtc",
                table: "WorkoutSessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                table: "WorkoutSessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RestDurationSeconds",
                table: "WorkoutSessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RestStartedAtUtc",
                table: "WorkoutSessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalPausedSeconds",
                table: "WorkoutSessions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSessions_Paused",
                table: "WorkoutSessions",
                sql: "\"PausedAtUtc\" IS NULL OR (\"Status\" = 'InProgress' AND \"CompletedAtUtc\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSessions_Rating",
                table: "WorkoutSessions",
                sql: "\"Rating\" IS NULL OR \"Rating\" BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSessions_RestDuration",
                table: "WorkoutSessions",
                sql: "\"RestDurationSeconds\" IS NULL OR \"RestDurationSeconds\" BETWEEN 0 AND 3600");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSessions_RestState",
                table: "WorkoutSessions",
                sql: "(\"RestStartedAtUtc\" IS NULL AND \"RestDurationSeconds\" IS NULL) OR (\"RestStartedAtUtc\" IS NOT NULL AND \"RestDurationSeconds\" IS NOT NULL AND \"Status\" = 'InProgress')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkoutSessions_TotalPausedSeconds",
                table: "WorkoutSessions",
                sql: "\"TotalPausedSeconds\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSessions_Paused",
                table: "WorkoutSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSessions_Rating",
                table: "WorkoutSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSessions_RestDuration",
                table: "WorkoutSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSessions_RestState",
                table: "WorkoutSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkoutSessions_TotalPausedSeconds",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "Feedback",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "PausedAtUtc",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "RestDurationSeconds",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "RestStartedAtUtc",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "TotalPausedSeconds",
                table: "WorkoutSessions");
        }
    }
}
