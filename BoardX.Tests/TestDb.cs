using BoardX.Data;
using BoardX.Models;
using BoardX.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardX.Tests;

// A real SQLite database with the app's migrations applied, so service rules run against the actual schema.
public sealed class TestDb : IDbContextFactory<AppDbContext>, IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<AppDbContext> _options;

    public TestDb()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        using var db = CreateDbContext();
        db.Database.Migrate();
    }

    public AppDbContext CreateDbContext() => new(_options);

    public KanbanService Service() => new(this, new NotifierService(this, [], NullLogger<NotifierService>.Instance));

    public int AddUser(string username, UserRole role)
    {
        using var db = CreateDbContext();
        var user = new User { Name = username, Username = username, PasswordHash = "x", Role = role };
        db.Users.Add(user);
        db.SaveChanges();
        return user.Id;
    }

    public int AddBoard(string name, string prefix)
    {
        using var db = CreateDbContext();
        var board = new Board { Name = name, KeyPrefix = prefix };
        db.Boards.Add(board);
        db.SaveChanges();
        return board.Id;
    }

    public void AddMember(int boardId, int userId, BoardLevel level)
    {
        using var db = CreateDbContext();
        db.BoardMembers.Add(new BoardMember { BoardId = boardId, UserId = userId, Level = level });
        db.SaveChanges();
    }

    public int AddItem(int boardId, WorkItemType type, string title, int userId, int? parentId = null, int? sprintId = null)
    {
        using var db = CreateDbContext();
        var board = db.Boards.First(b => b.Id == boardId);
        var item = new KanbanTask
        {
            BoardId = boardId, Type = type, Title = title, UserId = userId, ParentId = parentId, SprintId = sprintId,
            Status = KanbanTaskStatus.ToDo, Number = board.NextNumber++
        };
        db.KanbanTasks.Add(item);
        db.SaveChanges();
        return item.Id;
    }

    public void Block(int blockedId, int blockerId)
    {
        using var db = CreateDbContext();
        var blocked = db.KanbanTasks.Include(t => t.BlockedBy).First(t => t.Id == blockedId);
        blocked.BlockedBy.Add(db.KanbanTasks.First(t => t.Id == blockerId));
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();
}
