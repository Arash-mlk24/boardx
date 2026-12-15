using BoardX.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardX.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<KanbanTask> KanbanTasks => Set<KanbanTask>();
    public DbSet<DocFolder> DocFolders => Set<DocFolder>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentBlob> DocumentBlobs => Set<DocumentBlob>();
    public DbSet<TaskShare> TaskShares => Set<TaskShare>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<Board> Boards => Set<Board>();
    public DbSet<TaskActivity> TaskActivities => Set<TaskActivity>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();
    public DbSet<WorkLog> WorkLogs => Set<WorkLog>();
    public DbSet<UserAuditEntry> UserAudit => Set<UserAuditEntry>();
    public DbSet<SavedView> SavedViews => Set<SavedView>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<AttachmentBlob> AttachmentBlobs => Set<AttachmentBlob>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<BoardMember> BoardMembers => Set<BoardMember>();
    public DbSet<Label> Labels => Set<Label>();
    public DbSet<MergeRequestLink> MergeRequestLinks => Set<MergeRequestLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<KanbanTask>()
            .Property(t => t.Status)
            .HasConversion<string>();

        modelBuilder.Entity<KanbanTask>()
            .HasMany(t => t.Documents)
            .WithMany(d => d.Tasks);

        modelBuilder.Entity<KanbanTask>()
            .HasMany(t => t.Labels)
            .WithMany(l => l.Tasks)
            .UsingEntity(j => j.ToTable("TaskLabels"));

        modelBuilder.Entity<KanbanTask>()
            .HasMany(t => t.BlockedBy)
            .WithMany(t => t.Blocking)
            .UsingEntity<Dictionary<string, object>>("TaskBlocks",
                r => r.HasOne<KanbanTask>().WithMany().HasForeignKey("BlockerId").OnDelete(DeleteBehavior.Cascade),
                l => l.HasOne<KanbanTask>().WithMany().HasForeignKey("BlockedId").OnDelete(DeleteBehavior.Cascade));

        modelBuilder.Entity<Label>().HasIndex(l => l.Name).IsUnique();

        modelBuilder.Entity<MergeRequestLink>()
            .HasOne(m => m.Task).WithMany(t => t.MergeRequests).HasForeignKey(m => m.TaskId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<MergeRequestLink>().HasIndex(m => new { m.TaskId, m.Url }).IsUnique();

        modelBuilder.Entity<KanbanTask>()
            .HasOne(t => t.User)
            .WithMany(u => u.Tasks)
            .HasForeignKey(t => t.UserId);

        modelBuilder.Entity<KanbanTask>()
            .HasMany(t => t.AssociatedUsers)
            .WithMany()
            .UsingEntity(j => j.ToTable("TaskAssociatedUsers"));

        modelBuilder.Entity<KanbanTask>()
            .HasOne(t => t.Owner)
            .WithMany()
            .HasForeignKey(t => t.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<KanbanTask>()
            .Property(t => t.Type)
            .HasConversion<string>();

        modelBuilder.Entity<KanbanTask>()
            .Property(t => t.Discipline)
            .HasConversion<string>();

        modelBuilder.Entity<KanbanTask>()
            .HasOne(t => t.Board)
            .WithMany(b => b.Tasks)
            .HasForeignKey(t => t.BoardId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<KanbanTask>()
            .HasIndex(t => new { t.BoardId, t.Number })
            .IsUnique();

        // Deleting a parent leaves its children in place without a parent; the service clears the links first.
        modelBuilder.Entity<KanbanTask>()
            .HasOne(t => t.Parent)
            .WithMany(t => t.Children)
            .HasForeignKey(t => t.ParentId)
            .OnDelete(DeleteBehavior.ClientSetNull);

        modelBuilder.Entity<Board>()
            .HasIndex(b => b.KeyPrefix)
            .IsUnique();

        modelBuilder.Entity<BoardMember>(e =>
        {
            e.HasKey(m => new { m.BoardId, m.UserId });
            e.HasOne(m => m.Board).WithMany(b => b.Members).HasForeignKey(m => m.BoardId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskActivity>()
            .HasOne(a => a.Task)
            .WithMany(t => t.Activities)
            .HasForeignKey(a => a.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TaskActivity>()
            .HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Sprint>()
            .HasOne(s => s.Board)
            .WithMany(b => b.Sprints)
            .HasForeignKey(s => s.BoardId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Sprint>()
            .Property(s => s.State)
            .HasConversion<string>();

        modelBuilder.Entity<KanbanTask>()
            .HasOne(t => t.Sprint)
            .WithMany(s => s.Tasks)
            .HasForeignKey(t => t.SprintId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<TaskComment>()
            .HasOne(c => c.Task)
            .WithMany(t => t.Comments)
            .HasForeignKey(c => c.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TaskComment>()
            .HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WorkLog>()
            .HasOne(w => w.Task)
            .WithMany(t => t.WorkLogs)
            .HasForeignKey(w => w.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WorkLog>()
            .HasOne(w => w.User)
            .WithMany()
            .HasForeignKey(w => w.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WorkLog>()
            .HasIndex(w => new { w.UserId, w.StartedAt });

        modelBuilder.Entity<UserAuditEntry>().HasIndex(a => a.At);

        modelBuilder.Entity<SavedView>(e =>
        {
            e.HasOne(v => v.User).WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(v => v.Name).UseCollation("NOCASE");
            e.HasIndex(v => new { v.UserId, v.Name }).IsUnique();
        });

        modelBuilder.Entity<Attachment>()
            .HasOne(a => a.Task)
            .WithMany(t => t.Attachments)
            .HasForeignKey(a => a.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Attachment>()
            .HasOne(a => a.Comment)
            .WithMany(c => c.Attachments)
            .HasForeignKey(a => a.CommentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Attachment>()
            .HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Attachment>()
            .HasOne(a => a.Blob)
            .WithOne(b => b.Attachment)
            .HasForeignKey<AttachmentBlob>(b => b.AttachmentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AttachmentBlob>()
            .HasKey(b => b.AttachmentId);

        modelBuilder.Entity<User>()
            .Property(u => u.Calendar)
            .HasConversion<string>();

        modelBuilder.Entity<TaskShare>()
            .HasKey(s => new { s.TaskId, s.UserId });

        modelBuilder.Entity<TaskShare>()
            .HasOne(s => s.Task)
            .WithMany(t => t.Shares)
            .HasForeignKey(s => s.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TaskShare>()
            .HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TaskShare>()
            .Property(s => s.Permission)
            .HasConversion<string>();

        modelBuilder.Entity<Document>()
            .HasOne(d => d.Folder)
            .WithMany(f => f.Documents)
            .HasForeignKey(d => d.FolderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<DocumentBlob>()
            .HasKey(b => b.DocumentId);

        modelBuilder.Entity<Document>()
            .HasOne(d => d.Blob)
            .WithOne(b => b.Document)
            .HasForeignKey<DocumentBlob>(b => b.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<SystemSetting>().HasData(new SystemSetting
        {
            Id = 1,
            ActiveNotificationMethods = "Telegram",
            TelegramNotifyGroup = true,
            TelegramNotifyAssignee = false,
            TelegramBotToken = "",
            TelegramGroupId = "",
            TelegramTopicId = "",
            TelegramChannelId = "",
            TelegramProxyUrl = "",
            EmailServer = "",
            EmailPort = 587,
            EmailSenderEmail = "",
            EmailSenderPassword = "",
            EmailUseSSL = false,
            EmailReceiverEmails = ""
        });

        modelBuilder.Entity<Board>().HasData(
            new Board { Id = 1, Name = "Main", KeyPrefix = "BX", Description = "", NextNumber = 1 }
        );

        modelBuilder.Entity<DocFolder>().HasData(
            new DocFolder { Id = 1, Name = "General" }
        );
    }
}