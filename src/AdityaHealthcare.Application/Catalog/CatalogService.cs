using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AdityaHealthcare.Application.Catalog;

public record ServiceDto(
    int Id, string Name, string Slug, string Summary, string Description, string Icon,
    decimal? Price, int DurationMinutes, bool RequiresAddress, bool IsActive, int DisplayOrder);

public class SaveServiceRequest
{
    [Required, StringLength(80, MinimumLength = 3)] public string Name { get; set; } = "";
    [Required, StringLength(80), RegularExpression(Patterns.Slug, ErrorMessage = Patterns.SlugMessage)] public string Slug { get; set; } = "";
    [Required, StringLength(160)] public string Summary { get; set; } = "";
    [Required, StringLength(4000)] public string Description { get; set; } = "";
    [Required, StringLength(50), RegularExpression(Patterns.Icon)] public string Icon { get; set; } = "";
    [Range(1, 1_000_000)] public decimal? Price { get; set; }
    [Range(5, 1440)] public int DurationMinutes { get; set; }
    public bool RequiresAddress { get; set; }
    public bool IsActive { get; set; } = true;
    [Range(0, 1000)] public int DisplayOrder { get; set; }
}

public class CatalogService(IAppDbContext db)
{
    private static readonly Expression<Func<HealthService, ServiceDto>> ToDto = s => new ServiceDto(
        s.Id, s.Name, s.Slug, s.Summary, s.Description, s.Icon,
        s.Price, s.DurationMinutes, s.RequiresAddress, s.IsActive, s.DisplayOrder);

    public Task<List<ServiceDto>> ListAsync(bool includeInactive, CancellationToken ct) =>
        db.Services.AsNoTracking().Where(s => includeInactive || s.IsActive)
            .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name).Select(ToDto).ToListAsync(ct);

    public async Task<ServiceDto> GetBySlugAsync(string slug, CancellationToken ct) =>
        await db.Services.AsNoTracking().Where(s => s.Slug == slug && s.IsActive).Select(ToDto).SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException("The service");

    public async Task<ServiceDto> CreateAsync(SaveServiceRequest request, CancellationToken ct)
    {
        await EnsureSlugIsFreeAsync(request.Slug, null, ct);
        var service = new HealthService { Name = "", Slug = "", Summary = "", Description = "", Icon = "" };
        Apply(service, request);
        db.Services.Add(service);
        await db.SaveChangesAsync(ct);
        return ToDto.Compile()(service);
    }

    public async Task<ServiceDto> UpdateAsync(int id, SaveServiceRequest request, CancellationToken ct)
    {
        var service = await db.Services.FindAsync([id], ct) ?? throw new NotFoundException("The service");
        await EnsureSlugIsFreeAsync(request.Slug, id, ct);
        Apply(service, request);
        await db.SaveChangesAsync(ct);
        return ToDto.Compile()(service);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var service = await db.Services.FindAsync([id], ct) ?? throw new NotFoundException("The service");
        if (await db.Bookings.AnyAsync(b => b.ServiceId == id, ct))
            throw new ConflictException("This service has bookings, so it cannot be deleted. Hide it from the website instead.");
        db.Services.Remove(service);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureSlugIsFreeAsync(string slug, int? ownId, CancellationToken ct)
    {
        if (await db.Services.AnyAsync(s => s.Slug == slug && s.Id != ownId, ct))
            throw new ConflictException("Another service already uses this web address.");
    }

    private static void Apply(HealthService service, SaveServiceRequest request)
    {
        service.Name = request.Name.Trim();
        service.Slug = request.Slug;
        service.Summary = request.Summary.Trim();
        service.Description = request.Description.Trim();
        service.Icon = request.Icon;
        service.Price = request.Price;
        service.DurationMinutes = request.DurationMinutes;
        service.RequiresAddress = request.RequiresAddress;
        service.IsActive = request.IsActive;
        service.DisplayOrder = request.DisplayOrder;
    }
}
