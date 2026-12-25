using System.ComponentModel.DataAnnotations;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;

namespace AdityaHealthcare.Application.Auth;

public class RegisterRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [Required, RegularExpression(Patterns.Phone, ErrorMessage = Patterns.PhoneMessage)] public string Phone { get; set; } = "";
    [Required, RegularExpression(Patterns.Password, ErrorMessage = Patterns.PasswordMessage)] public string Password { get; set; } = "";
}

public class LoginRequest
{
    [Required, StringLength(254)] public string Email { get; set; } = "";
    [Required, StringLength(100)] public string Password { get; set; } = "";
}

public class UpdateProfileRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, RegularExpression(Patterns.Phone, ErrorMessage = Patterns.PhoneMessage)] public string Phone { get; set; } = "";
}

public class ChangePasswordRequest
{
    [Required, StringLength(100)] public string CurrentPassword { get; set; } = "";
    [Required, RegularExpression(Patterns.Password, ErrorMessage = Patterns.PasswordMessage)] public string NewPassword { get; set; } = "";
}

public class ForgotPasswordRequest
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
}

public class ResetPasswordRequest
{
    [Required, StringLength(200)] public string Token { get; set; } = "";
    [Required, RegularExpression(Patterns.Password, ErrorMessage = Patterns.PasswordMessage)] public string NewPassword { get; set; } = "";
}

public record UserDto(int Id, string FullName, string Email, string Phone, UserRole Role)
{
    public static UserDto From(User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role);
}

public record UserSession(AccessToken AccessToken, string RefreshToken, DateTime RefreshExpiresAtUtc, UserDto User);
