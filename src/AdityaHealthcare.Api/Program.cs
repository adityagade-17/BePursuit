using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using AdityaHealthcare.Api.Common;
using AdityaHealthcare.Api.Web;
using AdityaHealthcare.Application;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Infrastructure;
using AdityaHealthcare.Infrastructure.Persistence;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSingleton<PageRenderer>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Staff, p => p.RequireRole(nameof(UserRole.Staff), nameof(UserRole.Admin)))
    .AddPolicy(Policies.Admin, p => p.RequireRole(nameof(UserRole.Admin)));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (context, ct) => await Results.Problem(
        "Too many requests. Please wait a minute and try again.", statusCode: 429).ExecuteAsync(context.HttpContext);
    o.AddPolicy(RateLimits.Sensitive, PerClient(10));
    o.AddPolicy(RateLimits.Forms, PerClient(5));

    static Func<HttpContext, RateLimitPartition<string>> PerClient(int perMinute) => context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });
});

// JSON is left out on purpose: compressing responses that carry secrets over HTTPS can leak them.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ["text/html", "text/css", "text/javascript", "application/xml", "image/svg+xml"];
});

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStaticFiles(new StaticFileOptions
{
    // Library folders carry a version in their name, so browsers can keep them for a year.
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        c.Context.Request.Path.StartsWithSegments("/lib") ? "public, max-age=31536000, immutable" : "no-cache"
});
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");
app.MapFallback("/api/{**path}", () => Results.Problem("This address does not exist.", statusCode: 404));
app.MapFallback((PageRenderer pages) => pages.NotFound());

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().RunAsync();
}

await app.RunAsync();
