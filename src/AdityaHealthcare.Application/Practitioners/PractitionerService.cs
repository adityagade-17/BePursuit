using System.ComponentModel.DataAnnotations;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AdityaHealthcare.Application.Practitioners;

public record PractitionerDto(
    int Id, string FullName, string Specialty, string? Qualification, string? RegistrationNumber,
    string Phone, bool IsActive, List<int> ServiceIds);

public class SavePractitionerRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string FullName { get; set; } = "";
    [Required, StringLength(100)] public string Specialty { get; set; } = "";
    [StringLength(150)] public string? Qualification { get; set; }
    [StringLength(50)] public string? RegistrationNumber { get; set; }
    [Required, RegularExpression(Patterns.Phone, ErrorMessage = Patterns.PhoneMessage)] public string Phone { get; set; } = "";
    public bool IsActive { get; set; } = true;
    [MaxLength(100)] public List<int> ServiceIds { get; set; } = [];
}

public class PractitionerService(IAppDbContext db)
{
    public Task<PagedResult<PractitionerDto>> ListAsync(PageQuery query, CancellationToken ct)
    {
        var people = db.Practitioners.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            people = people.Where(p => p.FullName.Contains(term) || p.Specialty.Contains(term));
        }
        return people.OrderBy(p => p.FullName).ThenBy(p => p.Id).Select(p => new PractitionerDto(
            p.Id, p.FullName, p.Specialty, p.Qualification, p.RegistrationNumber, p.Phone, p.IsActive,
            p.Services.Select(s => s.Id).ToList())).ToPagedAsync(query, ct);
    }

    public async Task<int> CreateAsync(SavePractitionerRequest request, CancellationToken ct)
    {
        var person = new Practitioner { FullName = "", Specialty = "", Phone = "" };
        await ApplyAsync(person, request, ct);
        db.Practitioners.Add(person);
        await db.SaveChangesAsync(ct);
        return person.Id;
    }

    public async Task UpdateAsync(int id, SavePractitionerRequest request, CancellationToken ct)
    {
        var person = await db.Practitioners.Include(p => p.Services).SingleOrDefaultAsync(p => p.Id == id, ct)
                     ?? throw new NotFoundException("The practitioner");
        await ApplyAsync(person, request, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var person = await db.Practitioners.FindAsync([id], ct) ?? throw new NotFoundException("The practitioner");
        if (await db.Bookings.AnyAsync(b => b.PractitionerId == id, ct))
            throw new ConflictException("This practitioner has bookings, so the record cannot be deleted. Mark them as not working instead.");
        db.Practitioners.Remove(person);
        await db.SaveChangesAsync(ct);
    }

    private async Task ApplyAsync(Practitioner person, SavePractitionerRequest request, CancellationToken ct)
    {
        var ids = request.ServiceIds.Distinct().ToList();
        var services = await db.Services.Where(s => ids.Contains(s.Id)).ToListAsync(ct);
        if (services.Count != ids.Count) throw new InvalidRequestException("One of the chosen services no longer exists.");

        person.FullName = request.FullName.Trim();
        person.Specialty = request.Specialty.Trim();
        person.Qualification = request.Qualification.TrimToNull();
        person.RegistrationNumber = request.RegistrationNumber.TrimToNull();
        person.Phone = request.Phone.Trim();
        person.IsActive = request.IsActive;

        foreach (var removed in person.Services.Except(services).ToList()) person.Services.Remove(removed);
        foreach (var added in services.Except(person.Services).ToList()) person.Services.Add(added);
    }
}
