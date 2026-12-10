using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskTrackingSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStoryPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StoryPoints",
                table: "SprintTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SprintTasks_StoryPoints",
                table: "SprintTasks",
                sql: "[StoryPoints] IS NULL OR ([StoryPoints] >= 1 AND [StoryPoints] <= 100)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SprintTasks_StoryPoints",
                table: "SprintTasks");

            migrationBuilder.DropColumn(
                name: "StoryPoints",
                table: "SprintTasks");
        }
    }
}
