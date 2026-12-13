namespace BoardX.Models;

// Stored as a number: new roles are appended. What each role may do lives in RoleAccess.
public enum UserRole
{
    Member,
    Admin,
    SupportAgent,
    ProductManager,
    Developer
}
