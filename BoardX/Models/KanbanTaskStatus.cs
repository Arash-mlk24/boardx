namespace BoardX.Models;

public enum KanbanTaskStatus
{
    ToDo,
    InProgress,
    Review,
    Done,
    // Appended, not inserted: values are stored by name, and board order lives in BoardLists.
    Discovery,
    Testing
}
