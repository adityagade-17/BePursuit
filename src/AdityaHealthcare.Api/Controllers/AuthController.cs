using AdityaHealthcare.Api.Common;
using AdityaHealthcare.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AdityaHealthcare.Api.Controllers;

public record SessionResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);

[ApiController, Route("api/auth")]
public class AuthController(AuthService auth) : ControllerBase
{
    private const string RefreshCookie = "ah_refresh";

    [HttpPost("register"), EnableRateLimiting(RateLimits.Sensitive)]
    public async Task<SessionResponse> Register(RegisterRequest request, CancellationToken ct) =>
        StartSession(await auth.RegisterAsync(request, ct));

    [HttpPost("login"), EnableRateLimiting(RateLimits.Sensitive)]
    public async Task<SessionResponse> Login(LoginRequest request, CancellationToken ct) =>
        StartSession(await auth.LoginAsync(request, ct));

    /// <summary>Exchanges the refresh cookie for a new access token. Replies 204 when nobody is signed in.</summary>
    [HttpPost("refresh")]
    public async Task<ActionResult<SessionResponse>> Refresh(CancellationToken ct)
    {
        if (Request.Cookies[RefreshCookie] is not { Length: > 0 } token) return NoContent();
        try
        {
            return StartSession(await auth.RefreshAsync(token, ct));
        }
        catch (Application.Common.NotSignedInException)
        {
            Response.Cookies.Delete(RefreshCookie, CookieSettings(null));
            return NoContent();
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        Response.Cookies.Delete(RefreshCookie, CookieSettings(null));
        return NoContent();
    }

    [HttpPost("forgot-password"), EnableRateLimiting(RateLimits.Sensitive)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await auth.RequestPasswordResetAsync(request, ct);
        return NoContent();
    }

    [HttpPost("reset-password"), EnableRateLimiting(RateLimits.Sensitive)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [HttpGet("me"), Authorize]
    public Task<UserDto> Me(CancellationToken ct) => auth.GetProfileAsync(User.GetId(), ct);

    [HttpPut("me"), Authorize]
    public Task<UserDto> UpdateMe(UpdateProfileRequest request, CancellationToken ct) =>
        auth.UpdateProfileAsync(User.GetId(), request, ct);

    [HttpPost("change-password"), Authorize, EnableRateLimiting(RateLimits.Sensitive)]
    public async Task<SessionResponse> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        StartSession(await auth.ChangePasswordAsync(User.GetId(), request, ct));

    private SessionResponse StartSession(UserSession result)
    {
        // Scripts cannot read this cookie, and other websites cannot make the browser send it.
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, CookieSettings(result.RefreshExpiresAtUtc));
        return new SessionResponse(result.AccessToken.Value, result.AccessToken.ExpiresAtUtc, result.User);
    }

    private static CookieOptions CookieSettings(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires
    };
}
