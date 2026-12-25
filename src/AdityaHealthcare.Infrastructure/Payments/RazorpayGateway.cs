using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AdityaHealthcare.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Infrastructure.Payments;

public class RazorpayOptions
{
    public string KeyId { get; set; } = "";
    public string KeySecret { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public string ApiUrl { get; set; } = "https://api.razorpay.com/v1/";
}

public class RazorpayGateway : IPaymentGateway
{
    private readonly HttpClient _http;
    private readonly RazorpayOptions _options;
    private readonly ILogger<RazorpayGateway> _logger;

    public RazorpayGateway(HttpClient http, IOptions<RazorpayOptions> options, ILogger<RazorpayGateway> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
        _http.BaseAddress = new Uri(_options.ApiUrl);
        _http.Timeout = TimeSpan.FromSeconds(20);
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.KeyId}:{_options.KeySecret}"));
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
    }

    /// <summary>With no keys set, the site offers payment at the visit only.</summary>
    public bool IsEnabled => _options.KeyId.Length > 0 && _options.KeySecret.Length > 0;

    public string PublicKey => _options.KeyId;

    public Task<string> CreateOrderAsync(decimal amount, string currency, string receipt, CancellationToken ct) =>
        PostAsync("orders", new { amount = ToPaise(amount), currency, receipt }, null, ct);

    public Task<string> RefundAsync(string paymentId, decimal amount, string idempotencyKey, CancellationToken ct) =>
        PostAsync($"payments/{Uri.EscapeDataString(paymentId)}/refund", new { amount = ToPaise(amount) }, idempotencyKey, ct);

    public bool IsPaymentSignatureValid(string orderId, string paymentId, string signature) =>
        IsEnabled && IsSignatureValid($"{orderId}|{paymentId}", signature, _options.KeySecret);

    public bool IsWebhookSignatureValid(string rawBody, string signature) =>
        _options.WebhookSecret.Length > 0 && IsSignatureValid(rawBody, signature, _options.WebhookSecret);

    private static long ToPaise(decimal amount) => (long)(amount * 100);

    private static bool IsSignatureValid(string content, string signature, string secret)
    {
        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(content)));
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }

    private async Task<string> PostAsync(string path, object body, string? idempotencyKey, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };
            if (idempotencyKey is not null) request.Headers.Add("X-Refund-Idempotency", idempotencyKey);
            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Razorpay returned {Status} for {Path}: {Body}", (int)response.StatusCode, path,
                    await response.Content.ReadAsStringAsync(ct));
                throw new GatewayException("The payment service rejected the request. Please try again or pay at the visit.");
            }
            var result = await response.Content.ReadFromJsonAsync<IdResponse>(ct);
            return result?.Id ?? throw new GatewayException("The payment service sent an unexpected reply.");
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            _logger.LogError(ex, "Could not reach Razorpay for {Path}.", path);
            throw new GatewayException("The payment service is not responding. Please try again in a few minutes.");
        }
    }

    private sealed record IdResponse([property: JsonPropertyName("id")] string Id);
}
