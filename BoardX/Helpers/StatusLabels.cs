using BoardX.Models;

namespace BoardX.Helpers;

// English display text for each status; it doubles as the translation key in SharedResource.fa.resx.
public static class StatusLabels
{
    public static string For(KanbanTaskStatus status) => status switch
    {
        KanbanTaskStatus.ToDo => "To Do",
        KanbanTaskStatus.InProgress => "In Progress",
        KanbanTaskStatus.Review => "Review",
        KanbanTaskStatus.Done => "Done",
        KanbanTaskStatus.Discovery => "Discovery",
        KanbanTaskStatus.Testing => "Testing",
        _ => status.ToString()
    };
}
