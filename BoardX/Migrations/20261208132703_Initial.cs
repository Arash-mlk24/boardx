using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BoardX.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocFolders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocFolders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ActiveNotificationMethods = table.Column<string>(type: "TEXT", nullable: false),
                    DefaultAssociatedUserIds = table.Column<string>(type: "TEXT", nullable: false),
                    TelegramNotifyGroup = table.Column<bool>(type: "INTEGER", nullable: false),
                    TelegramNotifyAssignee = table.Column<bool>(type: "INTEGER", nullable: false),
                    TelegramBotToken = table.Column<string>(type: "TEXT", nullable: false),
                    TelegramGroupId = table.Column<string>(type: "TEXT", nullable: false),
                    TelegramTopicId = table.Column<string>(type: "TEXT", nullable: false),
                    TelegramChannelId = table.Column<string>(type: "TEXT", nullable: false),
                    TelegramProxyUrl = table.Column<string>(type: "TEXT", nullable: false),
                    EmailServer = table.Column<string>(type: "TEXT", nullable: false),
                    EmailPort = table.Column<int>(type: "INTEGER", nullable: false),
                    EmailSenderEmail = table.Column<string>(type: "TEXT", nullable: false),
                    EmailSenderPassword = table.Column<string>(type: "TEXT", nullable: false),
                    EmailUseSSL = table.Column<bool>(type: "INTEGER", nullable: false),
                    EmailReceiverEmails = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Username = table.Column<string>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    Role = table.Column<int>(type: "INTEGER", nullable: false),
                    IsBootstrapAdmin = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Documents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", nullable: false),
                    Size = table.Column<long>(type: "INTEGER", nullable: false),
                    FolderId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Documents_DocFolders_FolderId",
                        column: x => x.FolderId,
                        principalTable: "DocFolders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KanbanTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    Priority = table.Column<int>(type: "INTEGER", nullable: false),
                    DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedDeliveryDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsPrivate = table.Column<bool>(type: "INTEGER", nullable: false),
                    OwnerId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KanbanTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KanbanTasks_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_KanbanTasks_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DocumentBlobs",
                columns: table => new
                {
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Data = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentBlobs", x => x.DocumentId);
                    table.ForeignKey(
                        name: "FK_DocumentBlobs_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DocumentKanbanTask",
                columns: table => new
                {
                    DocumentsId = table.Column<int>(type: "INTEGER", nullable: false),
                    TasksId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentKanbanTask", x => new { x.DocumentsId, x.TasksId });
                    table.ForeignKey(
                        name: "FK_DocumentKanbanTask_Documents_DocumentsId",
                        column: x => x.DocumentsId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DocumentKanbanTask_KanbanTasks_TasksId",
                        column: x => x.TasksId,
                        principalTable: "KanbanTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaskAssociatedUsers",
                columns: table => new
                {
                    AssociatedUsersId = table.Column<int>(type: "INTEGER", nullable: false),
                    KanbanTaskId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskAssociatedUsers", x => new { x.AssociatedUsersId, x.KanbanTaskId });
                    table.ForeignKey(
                        name: "FK_TaskAssociatedUsers_KanbanTasks_KanbanTaskId",
                        column: x => x.KanbanTaskId,
                        principalTable: "KanbanTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskAssociatedUsers_Users_AssociatedUsersId",
                        column: x => x.AssociatedUsersId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaskShares",
                columns: table => new
                {
                    TaskId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    Permission = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskShares", x => new { x.TaskId, x.UserId });
                    table.ForeignKey(
                        name: "FK_TaskShares_KanbanTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "KanbanTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaskShares_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "DocFolders",
                columns: new[] { "Id", "Name" },
                values: new object[] { 1, "General" });

            migrationBuilder.InsertData(
                table: "SystemSettings",
                columns: new[] { "Id", "ActiveNotificationMethods", "DefaultAssociatedUserIds", "EmailPort", "EmailReceiverEmails", "EmailSenderEmail", "EmailSenderPassword", "EmailServer", "EmailUseSSL", "TelegramBotToken", "TelegramChannelId", "TelegramGroupId", "TelegramNotifyAssignee", "TelegramNotifyGroup", "TelegramProxyUrl", "TelegramTopicId" },
                values: new object[] { 1, "Telegram", "", 587, "", "", "", "", false, "", "", "", false, true, "", "" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentKanbanTask_TasksId",
                table: "DocumentKanbanTask",
                column: "TasksId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_FolderId",
                table: "Documents",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_KanbanTasks_OwnerId",
                table: "KanbanTasks",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_KanbanTasks_UserId",
                table: "KanbanTasks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskAssociatedUsers_KanbanTaskId",
                table: "TaskAssociatedUsers",
                column: "KanbanTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskShares_UserId",
                table: "TaskShares",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentBlobs");

            migrationBuilder.DropTable(
                name: "DocumentKanbanTask");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropTable(
                name: "TaskAssociatedUsers");

            migrationBuilder.DropTable(
                name: "TaskShares");

            migrationBuilder.DropTable(
                name: "Documents");

            migrationBuilder.DropTable(
                name: "KanbanTasks");

            migrationBuilder.DropTable(
                name: "DocFolders");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
