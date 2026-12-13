using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BoardX.Migrations
{
    /// <inheritdoc />
    public partial class WorkHierarchyAndBoards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BoardId",
                table: "KanbanTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Discipline",
                table: "KanbanTasks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsBug",
                table: "KanbanTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Number",
                table: "KanbanTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ParentId",
                table: "KanbanTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "StatusSetByRollup",
                table: "KanbanTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "KanbanTasks",
                type: "TEXT",
                nullable: false,
                defaultValue: "Technical");

            migrationBuilder.CreateTable(
                name: "Boards",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    KeyPrefix = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    IsArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                    NextNumber = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Boards", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TaskActivities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TaskId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: true),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    OldValue = table.Column<string>(type: "TEXT", nullable: true),
                    NewValue = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaskActivities_KanbanTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "KanbanTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskActivities_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "Boards",
                columns: new[] { "Id", "Description", "IsArchived", "KeyPrefix", "Name", "NextNumber" },
                values: new object[] { 1, "", false, "BX", "Main", 1 });

            // Existing tasks join the default board as Technical items, numbered by their old id.
            migrationBuilder.Sql("UPDATE KanbanTasks SET BoardId = 1, Number = Id;");
            migrationBuilder.Sql("UPDATE Boards SET NextNumber = (SELECT COALESCE(MAX(Number), 0) + 1 FROM KanbanTasks) WHERE Id = 1;");

            migrationBuilder.CreateIndex(
                name: "IX_KanbanTasks_BoardId_Number",
                table: "KanbanTasks",
                columns: new[] { "BoardId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KanbanTasks_ParentId",
                table: "KanbanTasks",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Boards_KeyPrefix",
                table: "Boards",
                column: "KeyPrefix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskActivities_TaskId",
                table: "TaskActivities",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskActivities_UserId",
                table: "TaskActivities",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_KanbanTasks_Boards_BoardId",
                table: "KanbanTasks",
                column: "BoardId",
                principalTable: "Boards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KanbanTasks_KanbanTasks_ParentId",
                table: "KanbanTasks",
                column: "ParentId",
                principalTable: "KanbanTasks",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KanbanTasks_Boards_BoardId",
                table: "KanbanTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_KanbanTasks_KanbanTasks_ParentId",
                table: "KanbanTasks");

            migrationBuilder.DropTable(
                name: "Boards");

            migrationBuilder.DropTable(
                name: "TaskActivities");

            migrationBuilder.DropIndex(
                name: "IX_KanbanTasks_BoardId_Number",
                table: "KanbanTasks");

            migrationBuilder.DropIndex(
                name: "IX_KanbanTasks_ParentId",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "BoardId",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "Discipline",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "IsBug",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "StatusSetByRollup",
                table: "KanbanTasks");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "KanbanTasks");
        }
    }
}
