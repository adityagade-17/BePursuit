namespace AdityaHealthcare.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public required string Phone { get; set; }
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Patient;
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<Booking> Bookings { get; } = [];
    public ICollection<RefreshToken> RefreshTokens { get; } = [];
    public ICollection<PasswordResetToken> PasswordResetTokens { get; } = [];
}
