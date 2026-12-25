using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Infrastructure.Background;
using AdityaHealthcare.Infrastructure.Email;
using AdityaHealthcare.Infrastructure.Payments;
using AdityaHealthcare.Infrastructure.Persistence;
using AdityaHealthcare.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace AdityaHealthcare.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<SiteOptions>().Bind(config.GetSection("Site")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<BookingOptions>().Bind(config.GetSection("Booking")).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<JwtOptions>().Bind(config.GetSection("Jwt")).ValidateDataAnnotations().ValidateOnStart();
        services.Configure<DatabaseOptions>(config.GetSection("Database"));
        services.Configure<EmailOptions>(config.GetSection("Email"));
        services.Configure<RazorpayOptions>(config.GetSection("Razorpay"));

        var connection = config.GetConnectionString("Default")
                         ?? throw new InvalidOperationException("The connection string \"Default\" is missing.");
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection, sql => sql.EnableRetryOnFailure()));
        services.AddScoped<IAppDbContext>(p => p.GetRequiredService<AppDbContext>());
        services.AddScoped<DatabaseInitializer>();

        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddHttpClient<IPaymentGateway, RazorpayGateway>();
        services.AddHostedService<MaintenanceWorker>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.GetSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });
        return services;
    }
}
