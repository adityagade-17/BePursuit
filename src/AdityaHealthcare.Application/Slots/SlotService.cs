using System.ComponentModel.DataAnnotations;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Application.Slots;

public record OpenSlotDto(int Id, DateTime StartUtc, int PlacesLeft);

public record SlotDto(int Id, int ServiceId, string ServiceName, DateTime StartUtc, int Capacity, int BookedCount, bool IsActive);

public class SlotQuery : PageQuery
{
    public int? ServiceId { get; set; }
    public DateOnly? From { get; set; }
}

public class CreateSlotsRequest : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a service.")] public int ServiceId { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    [Required, MinLength(1, ErrorMessage = "Choose at least one day.")] public List<DayOfWeek> Days { get; set; } = [];
    [Required, MinLength(1, ErrorMessage = "Add at least one time."), MaxLength(48)] public List<TimeOnly> Times { get; set; } = [];
    [Range(1, 500)] public int Capacity { get; set; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (ToDate < FromDate)
            yield return new ValidationResult("The end date must be on or after the start date.", [nameof(ToDate)]);
        else if (ToDate.DayNumber - FromDate.DayNumber > 92)
            yield return new ValidationResult("Create at most three months of slots at a time.", [nameof(ToDate)]);
    }
}

public record CreateSlotsResult(int Created, int Skipped);

public class UpdateSlotRequest
{
    [Range(1, 500)] public int Capacity { get; set; }
    public bool IsActive { get; set; }
}

public class SlotService(IAppDbContext db, IOptions<BookingOptions> options, TimeProvider clock)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public async Task<List<OpenSlotDto>> ListOpenAsync(int serviceId, CancellationToken ct)
    {
        var earliest = clock.GetUtcNow().UtcDateTime.AddMinutes(options.Value.MinimumNoticeMinutes);
        var latest = earliest.AddDays(30);
        return await db.TimeSlots.AsNoTracking()
            .Where(s => s.ServiceId == serviceId && s.Service.IsActive && s.IsActive
                        && s.BookedCount < s.Capacity && s.StartUtc >= earliest && s.StartUtc < latest)
            .OrderBy(s => s.StartUtc)
            .Select(s => new OpenSlotDto(s.Id, s.StartUtc, s.Capacity - s.BookedCount))
            .ToListAsync(ct);
    }

    public Task<PagedResult<SlotDto>> ListAsync(SlotQuery query, CancellationToken ct)
    {
        var from = query.From is { } date ? ToUtc(date, TimeOnly.MinValue) : clock.GetUtcNow().UtcDateTime;
        var slots = db.TimeSlots.AsNoTracking().Where(s => s.StartUtc >= from);
        if (query.ServiceId is { } id) slots = slots.Where(s => s.ServiceId == id);
        return slots.OrderBy(s => s.StartUtc).ThenBy(s => s.Id)
            .Select(s => new SlotDto(s.Id, s.ServiceId, s.Service.Name, s.StartUtc, s.Capacity, s.BookedCount, s.IsActive))
            .ToPagedAsync(query, ct);
    }

    /// <summary>Creates slots for every chosen day and time. Past times and slots that already exist are skipped.</summary>
    public async Task<CreateSlotsResult> CreateAsync(CreateSlotsRequest request, CancellationToken ct)
    {
        if (!await db.Services.AnyAsync(s => s.Id == request.ServiceId, ct)) throw new NotFoundException("The service");

        var now = clock.GetUtcNow().UtcDateTime;
        var starts = new HashSet<DateTime>();
        for (var day = request.FromDate; day <= request.ToDate; day = day.AddDays(1))
        {
            if (!request.Days.Contains(day.DayOfWeek)) continue;
            foreach (var time in request.Times) starts.Add(ToUtc(day, time));
        }

        var from = ToUtc(request.FromDate, TimeOnly.MinValue);
        var to = ToUtc(request.ToDate.AddDays(1), TimeOnly.MinValue);
        var existing = await db.TimeSlots
            .Where(s => s.ServiceId == request.ServiceId && s.StartUtc >= from && s.StartUtc < to)
            .Select(s => s.StartUtc).ToListAsync(ct);
        var toCreate = starts.Except(existing).Where(s => s > now).ToList();

        db.TimeSlots.AddRange(toCreate.Select(start => new TimeSlot
        {
            ServiceId = request.ServiceId,
            StartUtc = start,
            Capacity = request.Capacity
        }));
        await db.SaveChangesAsync(ct);
        return new CreateSlotsResult(toCreate.Count, starts.Count - toCreate.Count);
    }

    public async Task UpdateAsync(int id, UpdateSlotRequest request, CancellationToken ct)
    {
        // The capacity check is part of the UPDATE, so a booking made at the same moment cannot slip past it.
        var changed = await db.TimeSlots.Where(s => s.Id == id && s.BookedCount <= request.Capacity)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Capacity, request.Capacity).SetProperty(x => x.IsActive, request.IsActive), ct);
        if (changed > 0) return;
        if (!await db.TimeSlots.AnyAsync(s => s.Id == id, ct)) throw new NotFoundException("The time slot");
        throw new ConflictException("The capacity cannot be lower than the number of places already booked.");
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var slot = await db.TimeSlots.FindAsync([id], ct) ?? throw new NotFoundException("The time slot");
        if (await db.Bookings.AnyAsync(b => b.TimeSlotId == id, ct))
            throw new ConflictException("This slot has bookings, so it cannot be deleted. Close it instead.");
        db.TimeSlots.Remove(slot);
        await db.SaveChangesAsync(ct);
    }

    private DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), _zone);
}
