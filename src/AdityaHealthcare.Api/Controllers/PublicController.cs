using AdityaHealthcare.Api.Common;
using AdityaHealthcare.Application.Catalog;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Application.Enquiries;
using AdityaHealthcare.Application.Slots;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Api.Controllers;

public record SettingsResponse(bool OnlinePayments, string TimeZone, int PaymentWindowMinutes, int ChangeCutoffHours, string SiteName);

/// <summary>Endpoints anyone can call without an account.</summary>
[ApiController, Route("api")]
public class PublicController(
    CatalogService catalog, SlotService slots, EnquiryService enquiries, IPaymentGateway gateway,
    IOptions<BookingOptions> booking, IOptions<SiteOptions> site) : ControllerBase
{
    [HttpGet("settings")]
    public SettingsResponse Settings() => new(gateway.IsEnabled, booking.Value.TimeZone,
        booking.Value.PaymentWindowMinutes, booking.Value.ChangeCutoffHours, site.Value.Name);

    [HttpGet("services")]
    public Task<List<ServiceDto>> Services(CancellationToken ct) => catalog.ListAsync(false, ct);

    [HttpGet("services/{slug}")]
    public Task<ServiceDto> Service(string slug, CancellationToken ct) => catalog.GetBySlugAsync(slug, ct);

    [HttpGet("services/{id:int}/slots")]
    public Task<List<OpenSlotDto>> Slots(int id, CancellationToken ct) => slots.ListOpenAsync(id, ct);

    [HttpPost("enquiries"), EnableRateLimiting(RateLimits.Forms)]
    public async Task<IActionResult> CreateEnquiry(CreateEnquiryRequest request, CancellationToken ct)
    {
        await enquiries.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created);
    }
}
