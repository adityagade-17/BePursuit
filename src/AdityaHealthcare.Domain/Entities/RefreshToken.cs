namespace AdityaHealthcare.Domain.Entities;

/// <summary>Only the SHA-256 hash is stored, so a database leak does not expose usable tokens.</summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public required string TokenHash { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>True when the token was exchanged for a new one, false when it was signed out.</summary>
    public bool WasRotated { get; set; }
}
