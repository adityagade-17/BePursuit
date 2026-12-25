using AdityaHealthcare.Application.Common;
using Microsoft.AspNetCore.Identity;

namespace AdityaHealthcare.Infrastructure.Security;

/// <summary>Uses the ASP.NET Core Identity hasher: PBKDF2 with a random salt for every password.</summary>
public class PasswordService : IPasswordService
{
    private static readonly object Owner = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(Owner, password);

    public bool Verify(string hash, string password) =>
        _hasher.VerifyHashedPassword(Owner, hash, password) != PasswordVerificationResult.Failed;
}
