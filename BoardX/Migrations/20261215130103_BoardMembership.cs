using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BoardX.Migrations
{
    /// <inheritdoc />
    public partial class BoardMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AutoJoinNewUsers",
                table: "Boards",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DefaultLevel",
                table: "Boards",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "BoardMembers",
                columns: table => new
                {
                    BoardId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoardMembers", x => new { x.BoardId, x.UserId });
                    table.ForeignKey(
                        name: "FK_BoardMembers_Boards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "Boards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BoardMembers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Boards",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "AutoJoinNewUsers", "DefaultLevel" },
                values: new object[] { false, 1 });

            migrationBuilder.CreateIndex(
                name: "IX_BoardMembers_UserId",
                table: "BoardMembers",
                column: "UserId");

            // An item and everything under it now live on one board. Where a child sits on another board than the top
            // item of its tree, it moves to the top item's board and gets a new key there, logged as an automatic change.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "_BoardMove" AS
                SELECT t."Id" AS "TaskId", t."BoardId" AS "OldBoard", t."Number" AS "OldNumber",
                       COALESCE(gp."BoardId", p."BoardId") AS "NewBoard",
                       ROW_NUMBER() OVER (PARTITION BY COALESCE(gp."BoardId", p."BoardId") ORDER BY t."Id") AS "Rn"
                FROM "KanbanTasks" t
                JOIN "KanbanTasks" p ON p."Id" = t."ParentId"
                LEFT JOIN "KanbanTasks" gp ON gp."Id" = p."ParentId"
                WHERE t."BoardId" <> COALESCE(gp."BoardId", p."BoardId");
                """);

            migrationBuilder.Sql("""
                INSERT INTO "TaskActivities" ("TaskId", "UserId", "Kind", "OldValue", "NewValue", "CreatedAt")
                SELECT m."TaskId", NULL, 'Board', ob."KeyPrefix" || '-' || m."OldNumber",
                       nb."KeyPrefix" || '-' || (nb."NextNumber" + m."Rn" - 1), strftime('%Y-%m-%d %H:%M:%f', 'now')
                FROM "_BoardMove" m
                JOIN "Boards" ob ON ob."Id" = m."OldBoard"
                JOIN "Boards" nb ON nb."Id" = m."NewBoard";
                """);

            migrationBuilder.Sql("""
                UPDATE "KanbanTasks"
                SET "Number" = (SELECT nb."NextNumber" + m."Rn" - 1 FROM "_BoardMove" m JOIN "Boards" nb ON nb."Id" = m."NewBoard" WHERE m."TaskId" = "KanbanTasks"."Id"),
                    "SprintId" = CASE WHEN "SprintId" IN (SELECT s."Id" FROM "Sprints" s WHERE s."BoardId" = (SELECT m."NewBoard" FROM "_BoardMove" m WHERE m."TaskId" = "KanbanTasks"."Id"))
                                      THEN "SprintId" ELSE NULL END,
                    "BoardId" = (SELECT m."NewBoard" FROM "_BoardMove" m WHERE m."TaskId" = "KanbanTasks"."Id")
                WHERE "Id" IN (SELECT "TaskId" FROM "_BoardMove");
                """);

            migrationBuilder.Sql("""
                UPDATE "Boards"
                SET "NextNumber" = "NextNumber" + (SELECT COUNT(*) FROM "_BoardMove" m WHERE m."NewBoard" = "Boards"."Id")
                WHERE "Id" IN (SELECT "NewBoard" FROM "_BoardMove");
                """);

            migrationBuilder.Sql("""DROP TABLE "_BoardMove";""");

            // A blocker has to be on the same board as the item it blocks.
            migrationBuilder.Sql("""
                DELETE FROM "TaskBlocks"
                WHERE (SELECT "BoardId" FROM "KanbanTasks" WHERE "Id" = "BlockedId") <> (SELECT "BoardId" FROM "KanbanTasks" WHERE "Id" = "BlockerId");
                """);

            // Everyone keeps the access they had: every existing user becomes a Contributor on every existing board.
            migrationBuilder.Sql("""
                INSERT INTO "BoardMembers" ("BoardId", "UserId", "Level")
                SELECT b."Id", u."Id", 1 FROM "Boards" b CROSS JOIN "Users" u;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BoardMembers");

            migrationBuilder.DropColumn(
                name: "AutoJoinNewUsers",
                table: "Boards");

            migrationBuilder.DropColumn(
                name: "DefaultLevel",
                table: "Boards");
        }
    }
}
