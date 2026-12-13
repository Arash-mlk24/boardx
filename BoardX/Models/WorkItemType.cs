namespace BoardX.Models;

// Business and Support are top-level; Product items sit under either, Technical tasks under Product.
public enum WorkItemType
{
    Business,
    Support,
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
