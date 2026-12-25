using AdityaHealthcare.Api.Common;
using AdityaHealthcare.Application.Bookings;
using AdityaHealthcare.Application.Catalog;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Application.Dashboard;
using AdityaHealthcare.Application.Enquiries;
using AdityaHealthcare.Application.Payments;
using AdityaHealthcare.Application.Practitioners;
using AdityaHealthcare.Application.Slots;
using AdityaHealthcare.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdityaHealthcare.Api.Controllers.Admin;

[ApiController, Route("api/admin/dashboard"), Authorize(Policies.Staff)]
public class AdminDashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardDto> Get(CancellationToken ct) => dashboard.GetAsync(ct);
}

[ApiController, Route("api/admin/bookings"), Authorize(Policies.Staff)]
public class AdminBookingsController(BookingService bookings, PaymentService payments) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BookingDto>> List([FromQuery] BookingQuery query, CancellationToken ct) => bookings.ListForStaffAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<BookingDto> Get(int id, CancellationToken ct) => bookings.GetForStaffAsync(id, ct);

    [HttpPut("{id:int}/status")]
    public Task<BookingDto> SetStatus(int id, SetBookingStatusRequest request, CancellationToken ct) => bookings.SetStatusAsync(id, request, ct);

    [HttpPut("{id:int}/practitioner")]
    public Task<BookingDto> Assign(int id, AssignPractitionerRequest request, CancellationToken ct) => bookings.AssignAsync(id, request, ct);

    [HttpPut("{id:int}/amount")]
    public Task<BookingDto> SetAmount(int id, SetAmountRequest request, CancellationToken ct) => payments.SetAmountAsync(id, request, ct);

    [HttpPost("{id:int}/payment-received")]
    public Task<BookingDto> PaymentReceived(int id, CancellationToken ct) => payments.MarkReceivedAsync(id, ct);

    [HttpPost("{id:int}/refund"), Authorize(Policies.Admin)]
    public Task<BookingDto> Refund(int id, CancellationToken ct) => payments.RetryRefundAsync(id, ct);
}

[ApiController, Route("api/admin/enquiries"), Authorize(Policies.Staff)]
public class AdminEnquiriesController(EnquiryService enquiries) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<EnquiryDto>> List([FromQuery] EnquiryQuery query, CancellationToken ct) => enquiries.ListAsync(query, ct);

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateEnquiryRequest request, CancellationToken ct)
    {
        await enquiries.UpdateAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}"), Authorize(Policies.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await enquiries.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController, Route("api/admin/slots"), Authorize(Policies.Staff)]
public class AdminSlotsController(SlotService slots) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<SlotDto>> List([FromQuery] SlotQuery query, CancellationToken ct) => slots.ListAsync(query, ct);

    [HttpPost]
    public Task<CreateSlotsResult> Create(CreateSlotsRequest request, CancellationToken ct) => slots.CreateAsync(request, ct);

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateSlotRequest request, CancellationToken ct)
    {
        await slots.UpdateAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await slots.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController, Route("api/admin/services"), Authorize(Policies.Staff)]
public class AdminServicesController(CatalogService catalog) : ControllerBase
{
    /// <summary>Staff can read the list, because they need it to add slots.</summary>
    [HttpGet]
    public Task<List<ServiceDto>> List(CancellationToken ct) => catalog.ListAsync(true, ct);

    [HttpPost, Authorize(Policies.Admin)]
    public async Task<ActionResult<ServiceDto>> Create(SaveServiceRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await catalog.CreateAsync(request, ct));

    [HttpPut("{id:int}"), Authorize(Policies.Admin)]
    public Task<ServiceDto> Update(int id, SaveServiceRequest request, CancellationToken ct) => catalog.UpdateAsync(id, request, ct);

    [HttpDelete("{id:int}"), Authorize(Policies.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await catalog.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController, Route("api/admin/practitioners"), Authorize(Policies.Staff)]
public class AdminPractitionersController(PractitionerService practitioners) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PractitionerDto>> List([FromQuery] PageQuery query, CancellationToken ct) => practitioners.ListAsync(query, ct);

    [HttpPost, Authorize(Policies.Admin)]
    public async Task<IActionResult> Create(SavePractitionerRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new { id = await practitioners.CreateAsync(request, ct) });

    [HttpPut("{id:int}"), Authorize(Policies.Admin)]
    public async Task<IActionResult> Update(int id, SavePractitionerRequest request, CancellationToken ct)
    {
        await practitioners.UpdateAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}"), Authorize(Policies.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await practitioners.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController, Route("api/admin/users"), Authorize(Policies.Admin)]
public class AdminUsersController(UserAdminService users) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<UserAdminDto>> List([FromQuery] UserQuery query, CancellationToken ct) => users.ListAsync(query, ct);

    [HttpPost]
    public async Task<ActionResult<UserAdminDto>> Create(CreateUserRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await users.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public Task<UserAdminDto> Update(int id, UpdateUserRequest request, CancellationToken ct) =>
        users.UpdateAsync(id, User.GetId(), request, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await users.DeleteAsync(id, User.GetId(), ct);
        return NoContent();
    }
}
