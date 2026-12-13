namespace BoardX.Models;

// Ordered top-down: a parent is always exactly one level above its child.
public enum WorkItemType
{
    Business,
    Product,
    Technical
}

public enum Discipline
{
    Backend,
    Frontend,
    Mobile,
    Design,
    QA,
    DevOps
}
