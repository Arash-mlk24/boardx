using BoardX.Models;

namespace BoardX.Helpers;

// English display text doubles as the translation key in SharedResource.fa.resx.
public static class WorkItemLabels
{
    public static string For(WorkItemType type) => type switch
    {
        WorkItemType.Business => "Business requirement",
        WorkItemType.Support => "Support report",
        WorkItemType.Product => "Product item",
        WorkItemType.Technical => "Technical task",
        _ => type.ToString()
    };

    public static string AddChild(WorkItemType childType) => childType switch
    {
        WorkItemType.Product => "Add product item",
        WorkItemType.Technical => "Add technical task",
        _ => "Add item"
    };

    public static string ActivityKind(string kind) => kind switch
    {
        ActivityKinds.Created => "created this item",
        ActivityKinds.Status => "changed status",
        ActivityKinds.Title => "renamed it",
        ActivityKinds.Assignee => "changed assignee",
        ActivityKinds.Parent => "changed parent",
        ActivityKinds.Type => "changed type",
        ActivityKinds.Board => "moved it to another board",
        ActivityKinds.Comment => "commented",
        ActivityKinds.Sprint => "changed sprint",
        ActivityKinds.Estimate => "changed estimate",
        ActivityKinds.Labels => "changed labels",
        ActivityKinds.BlockedBy => "changed blockers",
        ActivityKinds.MergeRequest => "linked a merge request",
        ActivityKinds.Attachment => "changed attachments",
        ActivityKinds.Priority => "changed priority",
        _ => kind
    };
}

// Fixed in code for phase 1; the section headings stay English markdown so templates read the same for everyone.
public static class WorkItemTemplates
{
    public static string For(WorkItemType type) => type switch
    {
        WorkItemType.Support => "## What happened\n\n\n## Steps to reproduce\n\n\n## Impact\n\n\n## Who reported it\n\n",
        WorkItemType.Business => "## Goal\n\n\n## Why now\n\n\n## Success measure\n\n\n## Out of scope\n\n",
        WorkItemType.Product => "## Problem\n\n\n## User story\n\nAs a ..., I want ..., so that ...\n\n## Acceptance criteria\n\n- [ ] \n\n## Design\n\n\n## Notes\n\n",
        WorkItemType.Technical => "## Approach\n\n\n## Checklist\n\n- [ ] \n\n## Notes\n\n",
        _ => string.Empty
    };

    public static bool IsTemplate(string text) =>
        string.IsNullOrWhiteSpace(text) ||
        Enum.GetValues<WorkItemType>().Any(t => For(t).Trim() == text.Trim());

    public static bool HasUncheckedCriteria(string markdown) =>
        markdown.Split('\n').Any(l => l.TrimStart().StartsWith("- [ ]") && l.Trim().Length > "- [ ]".Length);
}
