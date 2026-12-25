using AdityaHealthcare.Application.Bookings;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Application.Dashboard;

public record DayCount(DateOnly Day, int Bookings);

public record ServiceCount(string Service, int Bookings);

public record DashboardDto(
    int VisitsToday, int NewEnquiries, int UnassignedVisits, int RefundsPending, decimal PaidThisMonth,
    List<DayCount> NextSevenDays, List<ServiceCount> TopServices, List<BookingDto> NextVisits);

public class DashboardService(IAppDbContext db, IOptions<BookingOptions> options, TimeProvider clock)
{
    public async Task<DashboardDto> GetAsync(CancellationToken ct)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, zone));
        DateTime Utc(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), zone);

        var start = Utc(today);
        var tomorrow = Utc(today.AddDays(1));
        var weekEnd = Utc(today.AddDays(7));
        var monthStart = Utc(new DateOnly(today.Year, today.Month, 1));
        var ninetyDaysAgo = now.AddDays(-90);

        var open = db.Bookings.AsNoTracking().Where(b => b.Status == BookingStatus.Confirmed);
        var week = await db.Bookings.AsNoTracking()
            .Where(b => b.Status != BookingStatus.Cancelled && b.TimeSlot.StartUtc >= start && b.TimeSlot.StartUtc < weekEnd)
            .Select(b => b.TimeSlot.StartUtc).ToListAsync(ct);
        var perDay = week.CountBy(s => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(s, zone))).ToDictionary();

        var top = await db.Bookings.AsNoTracking()
            .Where(b => b.Status != BookingStatus.Cancelled && b.CreatedAtUtc >= ninetyDaysAgo)
            .GroupBy(b => b.Service.Name)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count).Take(5).ToListAsync(ct);

        return new DashboardDto(
            week.Count(s => s < tomorrow),
            await db.Enquiries.CountAsync(e => e.Status == EnquiryStatus.New, ct),
            await open.CountAsync(b => b.PractitionerId == null && b.TimeSlot.StartUtc >= now, ct),
            await db.Payments.CountAsync(p => p.Status == PaymentStatus.RefundPending, ct),
            await db.Payments.Where(p => p.Status == PaymentStatus.Paid && p.PaidAtUtc >= monthStart).SumAsync(p => p.Amount ?? 0m, ct),
            Enumerable.Range(0, 7).Select(i => today.AddDays(i)).Select(d => new DayCount(d, perDay.GetValueOrDefault(d))).ToList(),
            top.Select(t => new ServiceCount(t.Name, t.Count)).ToList(),
            await open.Where(b => b.TimeSlot.StartUtc >= now).OrderBy(b => b.TimeSlot.StartUtc).ThenBy(b => b.Id)
                .Take(8).Select(BookingDto.Projection).ToListAsync(ct));
    }
}
