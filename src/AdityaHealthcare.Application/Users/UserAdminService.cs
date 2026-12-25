using System.ComponentModel.DataAnnotations;
using AdityaHealthcare.Application.Auth;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AdityaHealthcare.Application.Users;

public record UserAdminDto(int Id, string FullName, string Email, string Phone, UserRole Role, bool IsActive, DateTime CreatedAtUtc);

public class UserQuery : PageQuery
{
    public UserRole? Role { get; set; }
}

public class CreateUserRequest : RegisterRequest
{
    public UserRole Role { get; set; } = UserRole.Staff;
}

public class UpdateUserRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, RegularExpression(Patterns.Phone, ErrorMessage = Patterns.PhoneMessage)] public string Phone { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
}

public class UserAdminService(IAppDbContext db, IPasswordService passwords, AuthService auth, TimeProvider clock)
{
    public Task<PagedResult<UserAdminDto>> ListAsync(UserQuery query, CancellationToken ct)
    {
        var users = db.Users.AsNoTracking();
        if (query.Role is { } role) users = users.Where(u => u.Role == role);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            users = users.Where(u => u.FullName.Contains(term) || u.Email.Contains(term) || u.Phone.Contains(term));
        }
        return users.OrderByDescending(u => u.Id).Select(u => new UserAdminDto(
            u.Id, u.FullName, u.Email, u.Phone, u.Role, u.IsActive, u.CreatedAtUtc)).ToPagedAsync(query, ct);
    }

    public async Task<UserAdminDto> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var address = AuthService.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == address, ct))
            throw new ConflictException("An account with this email already exists.");

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = address,
            Phone = request.Phone.Trim(),
            PasswordHash = passwords.Hash(request.Password),
            Role = request.Role,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return Map(user);
    }

    public async Task<UserAdminDto> UpdateAsync(int id, int currentUserId, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct) ?? throw new NotFoundException("The user");
        if (id == currentUserId && (request.Role != user.Role || !request.IsActive))
            throw new ConflictException("You cannot change your own role or turn off your own account.");

        var accessChanged = user.Role != request.Role || (user.IsActive && !request.IsActive);
        user.FullName = request.FullName.Trim();
        user.Phone = request.Phone.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        if (accessChanged) await auth.RevokeAllAsync(id, ct);
        return Map(user);
    }

    /// <summary>Accounts with bookings are kept for the records and can only be turned off.</summary>
    public async Task DeleteAsync(int id, int currentUserId, CancellationToken ct)
    {
        if (id == currentUserId) throw new ConflictException("You cannot delete your own account.");
        var user = await db.Users.FindAsync([id], ct) ?? throw new NotFoundException("The user");
        if (await db.Bookings.AnyAsync(b => b.UserId == id, ct))
            throw new ConflictException("This user has bookings, so the account cannot be deleted. Turn it off instead.");
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
    }

    private static UserAdminDto Map(User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role, u.IsActive, u.CreatedAtUtc);
}
