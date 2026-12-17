namespace Leave.Api.Data;

public enum UserRole { Employee, Manager }

public sealed class User
{
    public long Id { get; set; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; }
}
