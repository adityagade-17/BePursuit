using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Application.Auth;

public class AuthService(
    IAppDbContext db, IPasswordService passwords, ITokenService tokens, IEmailSender email,
    IOptions<SiteOptions> site, TimeProvider clock)
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResetLifetime = TimeSpan.FromMinutes(30);

    /// <summary>Two open tabs can refresh at the same moment, so a just-rotated token still works briefly.</summary>
    private static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(30);

    private const string BadLogin = "The email or password is incorrect.";
    private const string SessionEnded = "Your session has ended. Please log in again.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string NormalizeEmail(string value) => value.Trim().ToLowerInvariant();

    public async Task<UserSession> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var address = NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == address, ct))
            throw new ConflictException("An account with this email already exists. Please log in instead.");

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = address,
            Phone = request.Phone.Trim(),
            PasswordHash = passwords.Hash(request.Password),
            Role = UserRole.Patient,
            CreatedAtUtc = Now
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return await IssueAsync(user, ct);
    }

    public async Task<UserSession> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var address = NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == address, ct);
        if (user is null)
        {
            // Do the same amount of work, so response time does not reveal which emails have accounts.
            passwords.Hash(request.Password);
            throw new NotSignedInException(BadLogin);
        }

        if (user.LockoutEndUtc > Now)
            throw new NotSignedInException("Too many failed attempts. Please try again in 15 minutes or reset your password.");

        if (!passwords.Verify(user.PasswordHash, request.Password))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedLogins)
            {
                user.LockoutEndUtc = Now + LockoutTime;
                user.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync(ct);
            throw new NotSignedInException(BadLogin);
        }

        if (!user.IsActive)
            throw new NotSignedInException("This account is turned off. Please contact us.");

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        return await IssueAsync(user, ct);
    }

    public async Task<UserSession> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = Secrets.Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.ExpiresAtUtc <= Now || !stored.User.IsActive)
            throw new NotSignedInException(SessionEnded);

        if (stored.RevokedAtUtc is { } revokedAt)
        {
            if (!stored.WasRotated)
                throw new NotSignedInException(SessionEnded);

            if (Now - revokedAt > RotationGrace)
            {
                // An old token came back long after it was replaced: it may have been stolen, so end every session.
                await RevokeAllAsync(stored.UserId, ct);
                throw new NotSignedInException(SessionEnded);
            }
        }
        else
        {
            stored.RevokedAtUtc = Now;
            stored.WasRotated = true;
        }

        return await IssueAsync(stored.User, ct);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(refreshToken)) return;
        var hash = Secrets.Hash(refreshToken);
        await db.RefreshTokens.Where(t => t.TokenHash == hash)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, Now).SetProperty(t => t.WasRotated, false), ct);
    }

    public async Task<UserDto> GetProfileAsync(int userId, CancellationToken ct) => UserDto.From(await FindAsync(userId, ct));

    public async Task<UserDto> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await FindAsync(userId, ct);
        user.FullName = request.FullName.Trim();
        user.Phone = request.Phone.Trim();
        await db.SaveChangesAsync(ct);
        return UserDto.From(user);
    }

    public async Task<UserSession> ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await FindAsync(userId, ct);
        if (!passwords.Verify(user.PasswordHash, request.CurrentPassword))
            throw new InvalidRequestException("The current password is incorrect.");

        user.PasswordHash = passwords.Hash(request.NewPassword);
        await RevokeAllAsync(userId, ct);
        return await IssueAsync(user, ct);
    }

    /// <summary>Always succeeds, so the response does not reveal whether the email has an account.</summary>
    public async Task RequestPasswordResetAsync(ForgotPasswordRequest request, CancellationToken ct)
    {
        var address = NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == address && u.IsActive, ct);
        if (user is null) return;

        var token = Secrets.NewToken();
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = Secrets.Hash(token),
            ExpiresAtUtc = Now + ResetLifetime
        });
        await db.SaveChangesAsync(ct);

        // The token goes after "#", so browsers never send it to servers or in Referer headers.
        await email.SendAsync(user.Email, "Reset your password",
            $"""
            Hello {user.FullName},

            Open this link within 30 minutes to choose a new password:
            {site.Value.BaseUrl}/reset-password#{token}

            If you did not ask for this, you can ignore this email.

            {site.Value.Name}
            """, ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var hash = Secrets.Hash(request.Token);
        var reset = await db.PasswordResetTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (reset is null || reset.UsedAtUtc is not null || reset.ExpiresAtUtc <= Now || !reset.User.IsActive)
            throw new InvalidRequestException("This link has expired or was already used. Please request a new one.");

        reset.UsedAtUtc = Now;
        reset.User.PasswordHash = passwords.Hash(request.NewPassword);
        reset.User.FailedLoginCount = 0;
        reset.User.LockoutEndUtc = null;
        await db.SaveChangesAsync(ct);
        await RevokeAllAsync(reset.UserId, ct);
    }

    public Task RevokeAllAsync(int userId, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.UserId == userId && (t.RevokedAtUtc == null || t.WasRotated))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, Now).SetProperty(t => t.WasRotated, false), ct);

    public Task<int> DeleteExpiredTokensAsync(CancellationToken ct)
    {
        var cutoff = Now;
        return db.RefreshTokens.Where(t => t.ExpiresAtUtc < cutoff).ExecuteDeleteAsync(ct);
    }

    private async Task<User> FindAsync(int id, CancellationToken ct) =>
        await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.IsActive, ct)
        ?? throw new NotSignedInException(SessionEnded);

    private async Task<UserSession> IssueAsync(User user, CancellationToken ct)
    {
        var refresh = Secrets.NewToken();
        var expires = Now + tokens.RefreshTokenLifetime;
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Secrets.Hash(refresh),
            CreatedAtUtc = Now,
            ExpiresAtUtc = expires
        });
        await db.SaveChangesAsync(ct);
        return new UserSession(tokens.CreateAccessToken(user), refresh, expires, UserDto.From(user));
    }
}
