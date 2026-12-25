namespace AdityaHealthcare.Api.Common;

public class SecurityHeadersMiddleware(RequestDelegate next)
{
    // Razorpay's payment window is the only outside code the site loads.
    private const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' https://checkout.razorpay.com; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: https://*.razorpay.com; " +
        "connect-src 'self' https://*.razorpay.com; " +
        "frame-src https://*.razorpay.com; " +
        "object-src 'none'; base-uri 'self'; form-action 'self' https://*.razorpay.com; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (context.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
        return next(context);
    }
}
