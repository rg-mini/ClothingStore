using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ClothingStore.Services.Payments
{
    public class RazorpayCredentials
    {
        public string KeyId { get; set; } = "";
        public string KeySecret { get; set; } = "";
        public string WebhookSecret { get; set; } = "";
    }

    public class RazorpaySettings
    {
        public string Mode { get; set; } = "Test";
        public int PendingPaymentMinutes { get; set; } = 30;
        public RazorpayCredentials Test { get; set; } = new();
        public RazorpayCredentials Live { get; set; } = new();

        public bool IsLive => string.Equals(Mode, "Live", StringComparison.OrdinalIgnoreCase);
        public RazorpayCredentials Active => IsLive ? Live : Test;
    }

    public record GatewayPayment(string Id, string OrderId, string Status, string? Method, long AmountPaise)
    {
        // Reads the "payment entity" returned by the API or sent in webhooks.
        public static GatewayPayment FromJson(JsonElement e)
        {
            string? S(string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            long amount = e.TryGetProperty("amount", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetInt64() : 0;
            return new GatewayPayment(S("id") ?? "", S("order_id") ?? "", S("status") ?? "", S("method"), amount);
        }
    }

    public interface IRazorpayGateway
    {
        string KeyId { get; }
        bool IsLive { get; }
        Task<string> CreateOrderAsync(long amountPaise, string receipt, CancellationToken ct = default);
        Task<GatewayPayment?> GetPaymentAsync(string paymentId, CancellationToken ct = default);
        Task<GatewayPayment?> CaptureAsync(string paymentId, long amountPaise, CancellationToken ct = default);
        bool VerifyPaymentSignature(string orderId, string paymentId, string signature);
        bool VerifyWebhookSignature(string body, string signature);
    }

    public class RazorpayGateway : IRazorpayGateway
    {
        private readonly HttpClient _http;
        private readonly RazorpaySettings _settings;
        private readonly ILogger<RazorpayGateway> _log;

        public RazorpayGateway(HttpClient http, IOptions<RazorpaySettings> settings, ILogger<RazorpayGateway> log)
        {
            _http = http;
            _settings = settings.Value;
            _log = log;
        }

        public bool IsLive => _settings.IsLive;
        public string KeyId => Creds.KeyId;

        // Refuses to run with missing keys, or with test keys in Live mode (and the other way round).
        private RazorpayCredentials Creds
        {
            get
            {
                var c = _settings.Active;
                if (string.IsNullOrWhiteSpace(c.KeyId) || string.IsNullOrWhiteSpace(c.KeySecret))
                    throw new InvalidOperationException($"Razorpay {_settings.Mode} keys are not configured.");
                string prefix = _settings.IsLive ? "rzp_live_" : "rzp_test_";
                if (!c.KeyId.StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidOperationException($"Razorpay mode is {_settings.Mode} but the key id does not start with {prefix}.");
                return c;
            }
        }

        public async Task<string> CreateOrderAsync(long amountPaise, string receipt, CancellationToken ct = default)
        {
            using var doc = await SendAsync(HttpMethod.Post, "orders",
                new { amount = amountPaise, currency = "INR", receipt }, ct);
            return doc.RootElement.GetProperty("id").GetString()
                   ?? throw new InvalidOperationException("Razorpay returned no order id.");
        }

        public async Task<GatewayPayment?> GetPaymentAsync(string paymentId, CancellationToken ct = default)
        {
            using var doc = await SendAsync(HttpMethod.Get, "payments/" + Uri.EscapeDataString(paymentId), null, ct);
            return GatewayPayment.FromJson(doc.RootElement);
        }

        public async Task<GatewayPayment?> CaptureAsync(string paymentId, long amountPaise, CancellationToken ct = default)
        {
            using var doc = await SendAsync(HttpMethod.Post, $"payments/{Uri.EscapeDataString(paymentId)}/capture",
                new { amount = amountPaise, currency = "INR" }, ct);
            return GatewayPayment.FromJson(doc.RootElement);
        }

        // The checkout popup signs "order_id|payment_id" with the key secret.
        public bool VerifyPaymentSignature(string orderId, string paymentId, string signature) =>
            HmacMatches(Creds.KeySecret, orderId + "|" + paymentId, signature);

        // Webhooks are signed over the raw request body with the webhook secret.
        public bool VerifyWebhookSignature(string body, string signature)
        {
            var secret = _settings.Active.WebhookSecret;
            return !string.IsNullOrWhiteSpace(secret) && HmacMatches(secret, body, signature);
        }

        private static bool HmacMatches(string key, string data, string signature)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            string expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
            string given = (signature ?? "").Trim().ToLowerInvariant();
            return given.Length == expected.Length &&
                   CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(given));
        }

        private async Task<JsonDocument> SendAsync(HttpMethod method, string url, object? body, CancellationToken ct)
        {
            var c = Creds;
            using var req = new HttpRequestMessage(method, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.ASCII.GetBytes($"{c.KeyId}:{c.KeySecret}")));
            if (body != null) req.Content = JsonContent.Create(body);

            using var res = await _http.SendAsync(req, ct);
            string text = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
            {
                _log.LogError("Razorpay call {Url} failed with {Status}: {Body}", url, (int)res.StatusCode, text);
                throw new HttpRequestException($"Razorpay returned {(int)res.StatusCode}.");
            }
            return JsonDocument.Parse(text);
        }
    }
}