using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Application.Payments;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Application.Bookings;

/// <summary>
/// Slot places and booking states change through conditional UPDATE statements inside a transaction.
/// The database therefore decides who wins when two requests arrive together, and a slot is never overbooked.
/// </summary>
public class BookingService(
    IAppDbContext db, PaymentService payments, IPaymentGateway gateway, BookingNotifier notifier,
    IOptions<BookingOptions> options, TimeProvider clock)
{
    private const string SlotTaken = "Sorry, that time has just been taken. Please choose another.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<BookingDto> CreateAsync(int userId, CreateBookingRequest request, CancellationToken ct)
    {
        var earliest = Now.AddMinutes(options.Value.MinimumNoticeMinutes);
        var slot = await db.TimeSlots.AsNoTracking().Include(s => s.Service)
            .SingleOrDefaultAsync(s => s.Id == request.TimeSlotId, ct) ?? throw new NotFoundException("The time slot");
        var service = slot.Service;

        if (!service.IsActive || !slot.IsActive || slot.StartUtc < earliest) throw new ConflictException(SlotTaken);
        if (service.RequiresAddress && string.IsNullOrWhiteSpace(request.Address))
            throw new InvalidRequestException("Please enter the address for the visit.");

        var online = request.PaymentMethod == PaymentMethod.Online;
        if (online && !gateway.IsEnabled)
            throw new InvalidRequestException("Online payment is not available right now. Please choose to pay at the visit.");
        if (online && service.Price is null)
            throw new InvalidRequestException("The price of this service is confirmed later, so it cannot be paid online yet.");

        var reference = Secrets.NewReference();
        await db.InTransactionAsync(async token =>
        {
            if (!await TakePlaceAsync(slot.Id, slot.ServiceId, token)) throw new ConflictException(SlotTaken);
            db.Bookings.Add(new Booking
            {
                Reference = reference,
                UserId = userId,
                ServiceId = service.Id,
                TimeSlotId = slot.Id,
                PatientName = request.PatientName.Trim(),
                ContactPhone = request.ContactPhone.Trim(),
                Address = service.RequiresAddress ? request.Address.TrimToNull() : null,
                Notes = request.Notes.TrimToNull(),
                Status = online ? BookingStatus.PendingPayment : BookingStatus.Confirmed,
                CreatedAtUtc = Now,
                Payment = new Payment
                {
                    Method = request.PaymentMethod,
                    Status = PaymentStatus.Due,
                    Amount = service.Price,
                    CreatedAtUtc = Now
                }
            });
            await db.SaveChangesAsync(token);
        }, ct);

        var booking = await GetAsync(b => b.Reference == reference, ct);
        if (!online) await notifier.ConfirmedAsync(booking, ct);
        return booking;
    }

    public async Task<PagedResult<BookingDto>> ListForUserAsync(int userId, PageQuery query, CancellationToken ct)
    {
        var page = await db.Bookings.AsNoTracking().Where(b => b.UserId == userId)
            .OrderByDescending(b => b.TimeSlot.StartUtc).ThenByDescending(b => b.Id)
            .Select(BookingDto.Projection).ToPagedAsync(query, ct);
        return page with { Items = page.Items.Select(WithRules).ToList() };
    }

    public Task<BookingDto> GetForUserAsync(int userId, int id, CancellationToken ct) =>
        GetAsync(b => b.Id == id && b.UserId == userId, ct);

    public Task<BookingDto> GetForStaffAsync(int id, CancellationToken ct) => GetAsync(b => b.Id == id, ct);

    public Task<PagedResult<BookingDto>> ListForStaffAsync(BookingQuery query, CancellationToken ct)
    {
        var bookings = db.Bookings.AsNoTracking();
        if (query.Status is { } status) bookings = bookings.Where(b => b.Status == status);
        if (query.PaymentStatus is { } payment) bookings = bookings.Where(b => b.Payment.Status == payment);
        if (query.ServiceId is { } serviceId) bookings = bookings.Where(b => b.ServiceId == serviceId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            bookings = bookings.Where(b => b.Reference.Contains(term) || b.PatientName.Contains(term) || b.ContactPhone.Contains(term));
        }
        return bookings.OrderByDescending(b => b.TimeSlot.StartUtc).ThenByDescending(b => b.Id)
            .Select(BookingDto.Projection).ToPagedAsync(query, ct);
    }

    public async Task<BookingDto> RescheduleAsync(int userId, int id, RescheduleRequest request, CancellationToken ct)
    {
        var booking = await GetForUserAsync(userId, id, ct);
        if (booking.Status != BookingStatus.Confirmed || !booking.CanChange)
            throw new ConflictException("This booking can no longer be moved online. Please contact us.");

        var earliest = Now.AddMinutes(options.Value.MinimumNoticeMinutes);
        var oldSlotId = await db.Bookings.Where(b => b.Id == id).Select(b => b.TimeSlotId).SingleAsync(ct);
        if (oldSlotId == request.TimeSlotId) return booking;
        if (!await db.TimeSlots.AnyAsync(s => s.Id == request.TimeSlotId && s.StartUtc >= earliest, ct))
            throw new ConflictException(SlotTaken);

        await db.InTransactionAsync(async token =>
        {
            if (!await TakePlaceAsync(request.TimeSlotId, booking.ServiceId, token)) throw new ConflictException(SlotTaken);

            // A new time may not suit the practitioner, so staff assign one again.
            var moved = await db.Bookings
                .Where(b => b.Id == id && b.TimeSlotId == oldSlotId && b.Status == BookingStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.TimeSlotId, request.TimeSlotId)
                    .SetProperty(b => b.PractitionerId, (int?)null), token);
            if (moved == 0) throw new ConflictException("This booking has just changed. Please reload the page.");
            await ReleasePlaceAsync(oldSlotId, token);
        }, ct);

        var updated = await GetForUserAsync(userId, id, ct);
        await notifier.MovedAsync(updated, ct);
        return updated;
    }

    public async Task<BookingDto> CancelForUserAsync(int userId, int id, CancelBookingRequest request, CancellationToken ct)
    {
        var booking = await GetForUserAsync(userId, id, ct);
        if (!booking.CanChange)
            throw new ConflictException("This booking can no longer be cancelled online. Please contact us.");
        return await CancelAsync(id, request.Reason.TrimToNull() ?? "Cancelled by the patient", ct);
    }

    public async Task<BookingDto> SetStatusAsync(int id, SetBookingStatusRequest request, CancellationToken ct)
    {
        switch (request.Status)
        {
            case BookingStatus.Cancelled:
                return await CancelAsync(id, request.Reason.TrimToNull() ?? "Cancelled by our team", ct);

            case BookingStatus.Completed or BookingStatus.NoShow:
                var changed = await db.Bookings.Where(b => b.Id == id && b.Status == BookingStatus.Confirmed)
                    .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, request.Status), ct);
                var booking = await GetForStaffAsync(id, ct);
                return changed > 0 ? booking : throw new ConflictException("Only a confirmed booking can be closed.");

            default:
                throw new InvalidRequestException("Choose completed, no-show or cancelled.");
        }
    }

    public async Task<BookingDto> AssignAsync(int id, AssignPractitionerRequest request, CancellationToken ct)
    {
        var booking = await GetForStaffAsync(id, ct);
        if (request.PractitionerId is { } person &&
            !await db.Practitioners.AnyAsync(p => p.Id == person && p.IsActive && p.Services.Any(s => s.Id == booking.ServiceId), ct))
            throw new InvalidRequestException("This practitioner does not offer this service.");

        var changed = await db.Bookings
            .Where(b => b.Id == id && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.PendingPayment))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.PractitionerId, request.PractitionerId), ct);
        if (changed == 0) throw new ConflictException("This booking is already closed.");
        return await GetForStaffAsync(id, ct);
    }

    /// <summary>Gives back slots held by online bookings that were never paid. Returns how many were released.</summary>
    public async Task<int> ReleaseUnpaidAsync(CancellationToken ct)
    {
        var cutoff = Now.AddMinutes(-options.Value.PaymentWindowMinutes);
        var expired = await db.Bookings.Where(b => b.Status == BookingStatus.PendingPayment && b.CreatedAtUtc < cutoff)
            .OrderBy(b => b.Id).Select(b => b.Id).Take(100).ToListAsync(ct);
        var released = 0;
        foreach (var id in expired)
        {
            if (await CloseAsync(id, "Payment was not completed in time", onlyUnpaid: true, ct)) released++;
        }
        return released;
    }

    private async Task<BookingDto> CancelAsync(int id, string reason, CancellationToken ct)
    {
        if (!await CloseAsync(id, reason, onlyUnpaid: false, ct))
        {
            await GetForStaffAsync(id, ct);
            throw new ConflictException("This booking is already closed.");
        }
        await payments.TryRefundAsync(id, ct);
        var booking = await GetForStaffAsync(id, ct);
        await notifier.CancelledAsync(booking, ct);
        return booking;
    }

    private async Task<bool> CloseAsync(int id, string reason, bool onlyUnpaid, CancellationToken ct)
    {
        var closed = false;
        await db.InTransactionAsync(async token =>
        {
            closed = false;
            var now = Now;
            var rows = await db.Bookings
                .Where(b => b.Id == id && (b.Status == BookingStatus.PendingPayment || (!onlyUnpaid && b.Status == BookingStatus.Confirmed)))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Status, BookingStatus.Cancelled)
                    .SetProperty(b => b.CancelledAtUtc, now)
                    .SetProperty(b => b.CancellationReason, reason), token);
            if (rows == 0) return;

            var slotId = await db.Bookings.Where(b => b.Id == id).Select(b => b.TimeSlotId).SingleAsync(token);
            await ReleasePlaceAsync(slotId, token);
            await db.Payments.Where(p => p.BookingId == id && p.Status == PaymentStatus.Due)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Cancelled), token);
            await db.Payments.Where(p => p.BookingId == id && p.Status == PaymentStatus.Paid)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.RefundPending), token);
            closed = true;
        }, ct);
        return closed;
    }

    private async Task<bool> TakePlaceAsync(int slotId, int serviceId, CancellationToken ct) =>
        await db.TimeSlots
            .Where(s => s.Id == slotId && s.ServiceId == serviceId && s.IsActive && s.BookedCount < s.Capacity)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.BookedCount, x => x.BookedCount + 1), ct) == 1;

    private Task ReleasePlaceAsync(int slotId, CancellationToken ct) =>
        db.TimeSlots.Where(s => s.Id == slotId && s.BookedCount > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.BookedCount, x => x.BookedCount - 1), ct);

    private async Task<BookingDto> GetAsync(System.Linq.Expressions.Expression<Func<Booking, bool>> filter, CancellationToken ct) =>
        WithRules(await db.Bookings.AsNoTracking().Where(filter).Select(BookingDto.Projection).SingleOrDefaultAsync(ct)
                  ?? throw new NotFoundException("The booking"));

    private BookingDto WithRules(BookingDto b) => b with
    {
        CanChange = b.Status is BookingStatus.Confirmed or BookingStatus.PendingPayment
                    && b.StartUtc > Now.AddHours(options.Value.ChangeCutoffHours)
    };
}
