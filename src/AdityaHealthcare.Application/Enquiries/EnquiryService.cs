using System.ComponentModel.DataAnnotations;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Application.Enquiries;

public class CreateEnquiryRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string Name { get; set; } = "";
    [Required, RegularExpression(Patterns.Phone, ErrorMessage = Patterns.PhoneMessage)] public string Phone { get; set; } = "";
    [EmailAddress, StringLength(254)] public string? Email { get; set; }
    public int? ServiceId { get; set; }
    [StringLength(100)] public string? PreferredTime { get; set; }
    [StringLength(1000)] public string? Message { get; set; }

    /// <summary>Hidden from people on the page. Only automated spam fills it in.</summary>
    [StringLength(200)] public string? Website { get; set; }
}

public record EnquiryDto(
    int Id, string Name, string Phone, string? Email, string? ServiceName, string? PreferredTime,
    string? Message, EnquiryStatus Status, string? StaffNotes, DateTime CreatedAtUtc);

public class EnquiryQuery : PageQuery
{
    public EnquiryStatus? Status { get; set; }
}

public class UpdateEnquiryRequest
{
    public EnquiryStatus Status { get; set; }
    [StringLength(2000)] public string? StaffNotes { get; set; }
}

public class EnquiryService(IAppDbContext db, IEmailSender email, IOptions<SiteOptions> site, TimeProvider clock)
{
    public async Task CreateAsync(CreateEnquiryRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(request.Website)) return;
        if (request.ServiceId is { } id && !await db.Services.AnyAsync(s => s.Id == id && s.IsActive, ct))
            throw new InvalidRequestException("That service is not available any more.");

        db.Enquiries.Add(new Enquiry
        {
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Email = request.Email.TrimToNull(),
            ServiceId = request.ServiceId,
            PreferredTime = request.PreferredTime.TrimToNull(),
            Message = request.Message.TrimToNull(),
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);

        // The email leaves out the message, because people may describe their health in it.
        if (site.Value.Email.Length > 0)
            await email.SendAsync(site.Value.Email, "New enquiry on the website",
                $"A new enquiry is waiting for a call back.\n\nOpen it here: {site.Value.BaseUrl}/admin#enquiries", ct);
    }

    public Task<PagedResult<EnquiryDto>> ListAsync(EnquiryQuery query, CancellationToken ct)
    {
        var enquiries = db.Enquiries.AsNoTracking();
        if (query.Status is { } status) enquiries = enquiries.Where(e => e.Status == status);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            enquiries = enquiries.Where(e => e.Name.Contains(term) || e.Phone.Contains(term));
        }
        return enquiries.OrderByDescending(e => e.Id).Select(e => new EnquiryDto(
            e.Id, e.Name, e.Phone, e.Email, e.Service == null ? null : e.Service.Name, e.PreferredTime,
            e.Message, e.Status, e.StaffNotes, e.CreatedAtUtc)).ToPagedAsync(query, ct);
    }

    public async Task UpdateAsync(int id, UpdateEnquiryRequest request, CancellationToken ct)
    {
        var enquiry = await db.Enquiries.FindAsync([id], ct) ?? throw new NotFoundException("The enquiry");
        enquiry.Status = request.Status;
        enquiry.StaffNotes = request.StaffNotes.TrimToNull();
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        if (await db.Enquiries.Where(e => e.Id == id).ExecuteDeleteAsync(ct) == 0) throw new NotFoundException("The enquiry");
    }
}
