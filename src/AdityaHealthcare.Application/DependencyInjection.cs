using AdityaHealthcare.Application.Auth;
using AdityaHealthcare.Application.Bookings;
using AdityaHealthcare.Application.Catalog;
using AdityaHealthcare.Application.Dashboard;
using AdityaHealthcare.Application.Enquiries;
using AdityaHealthcare.Application.Payments;
using AdityaHealthcare.Application.Practitioners;
using AdityaHealthcare.Application.Slots;
using AdityaHealthcare.Application.Users;
using Microsoft.Extensions.DependencyInjection;

namespace AdityaHealthcare.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddScoped<AuthService>()
        .AddScoped<UserAdminService>()
        .AddScoped<CatalogService>()
        .AddScoped<SlotService>()
        .AddScoped<PractitionerService>()
        .AddScoped<EnquiryService>()
        .AddScoped<BookingNotifier>()
        .AddScoped<BookingService>()
        .AddScoped<PaymentService>()
        .AddScoped<DashboardService>();
}
