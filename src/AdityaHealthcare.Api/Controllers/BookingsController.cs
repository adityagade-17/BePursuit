using System.Text;
using AdityaHealthcare.Api.Common;
using AdityaHealthcare.Application.Bookings;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdityaHealthcare.Api.Controllers;

/// <summary>A signed-in person's own bookings.</summary>
[ApiController, Route("api/bookings"), Authorize]
public class BookingsController(BookingService bookings) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BookingDto>> List([FromQuery] PageQuery query, CancellationToken ct) =>
        bookings.ListForUserAsync(User.GetId(), query, ct);

    [HttpGet("{id:int}")]
    public Task<BookingDto> Get(int id, CancellationToken ct) => bookings.GetForUserAsync(User.GetId(), id, ct);

    [HttpPost]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingRequest request, CancellationToken ct)
    {
        var booking = await bookings.CreateAsync(User.GetId(), request, ct);
        return CreatedAtAction(nameof(Get), new { id = booking.Id }, booking);
    }

    [HttpPut("{id:int}/time")]
    public Task<BookingDto> Reschedule(int id, RescheduleRequest request, CancellationToken ct) =>
        bookings.RescheduleAsync(User.GetId(), id, request, ct);

    [HttpPost("{id:int}/cancel")]
    public Task<BookingDto> Cancel(int id, CancelBookingRequest request, CancellationToken ct) =>
        bookings.CancelForUserAsync(User.GetId(), id, request, ct);
}

[ApiController, Route("api/payments"), Authorize]
public class PaymentsController(PaymentService payments) : ControllerBase
{
    [HttpPost("order")]
    public Task<CheckoutDto> CreateOrder(CreateOrderRequest request, CancellationToken ct) =>
        payments.CreateOrderAsync(User.GetId(), request, ct);

    [HttpPost("verify")]
    public Task<BookingDto> Verify(VerifyPaymentRequest request, CancellationToken ct) =>
        payments.VerifyAsync(User.GetId(), request, ct);

    /// <summary>Razorpay calls this. The signature covers the exact bytes, so the body is read as text.</summary>
    [HttpPost("webhook"), AllowAnonymous, RequestSizeLimit(1_000_000)]
    public async Task<IActionResult> Webhook([FromHeader(Name = "X-Razorpay-Signature")] string signature, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        await payments.HandleWebhookAsync(await reader.ReadToEndAsync(ct), signature, ct);
        return Ok();
    }
}
