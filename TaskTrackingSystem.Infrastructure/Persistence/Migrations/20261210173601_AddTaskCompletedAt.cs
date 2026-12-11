using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskTrackingSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskCompletedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAtUtc",
                table: "SprintTasks",
                type: "datetime2",
                nullable: true);

            // Backfill existing Done tasks so sprint history is usable straight away. There is no record of
            // when they were really completed, so use the last time the row changed (or its creation time).
            // Set-based and limited to rows still missing a value, so it is safe on production data.
            migrationBuilder.Sql(
                """
                UPDATE [SprintTasks]
                SET [CompletedAtUtc] = COALESCE([UpdatedAtUtc], [CreatedAtUtc])
                WHERE [Status] = N'Done' AND [CompletedAtUtc] IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                table: "SprintTasks");
        }
    }
}
