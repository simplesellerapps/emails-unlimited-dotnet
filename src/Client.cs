using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EmailsUnlimited;

public sealed class ApiException : Exception
{
    public int Status { get; }
    public string Code { get; }
    public string? Detail { get; }
    public string? IdempotencyKey { get; }
    public TimeSpan? RetryAfter { get; }

    internal ApiException(int status, string code, string? key, string? detail = null,
        TimeSpan? retryAfter = null, Exception? cause = null)
        : base($"Emailing Unlimited returned HTTP {status} ({code})", cause)
    {
        Status = status;
        Code = code;
        Detail = detail;
        IdempotencyKey = key;
        RetryAfter = retryAfter;
    }
}

public sealed class Client
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };
    private readonly Uri origin;
    private readonly string key;
    public Contacts Contacts { get; }

    public Client(string? apiKey = null, string? baseUrl = null)
    {
        key = Header(apiKey ?? Environment.GetEnvironmentVariable("PLATFORM_API_KEY"));
        origin = new Uri(baseUrl ?? Environment.GetEnvironmentVariable("PLATFORM_API_BASE_URL")
            ?? "https://emailingunlimited.com", UriKind.Absolute);
        bool local = origin.Scheme == "http" && origin.Host is "localhost" or "127.0.0.1" or "[::1]";
        if ((!local && origin.Scheme != "https") || origin.UserInfo != "" || origin.PathAndQuery != "/" || origin.Fragment != "")
            throw new ArgumentException("Expected an HTTPS origin or loopback HTTP origin");
        Contacts = new Contacts(this);
    }

    private static string Header(string? value) =>
        value != null && Regex.IsMatch(value, @"\A[!-~]+\z") ? value :
            throw new ArgumentException("Supply a nonempty key without whitespace or control characters");

    public async Task<JsonElement> CallAsync(string operation, object? input = null,
        string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        if (!Routes.All.TryGetValue(operation, out var route))
            throw new ArgumentException("Unknown API operation", nameof(operation));
        var fields = JsonSerializer.SerializeToElement(input ?? new { }).EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value);
        string path = route.Path;
        if (path.Contains("{id}"))
        {
            if (!fields.TryGetValue("id", out var id) || !Regex.IsMatch(id.ToString(), @"\A[A-Za-z0-9_-]+\z"))
                throw new ArgumentException("Invalid or missing id");
            path = path.Replace("{id}", id.ToString());
            fields.Remove("id");
        }
        string? body = null;
        string? writeKey = null;
        if (route.Method == "POST")
        {
            writeKey = Header(idempotencyKey ?? Guid.NewGuid().ToString());
            body = JsonSerializer.Serialize(fields);
        }
        else if (fields.Count > 0)
        {
            path += "?" + string.Join("&", fields.Where(p => p.Value.ValueKind != JsonValueKind.Null)
                .Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value.ToString())));
        }

        for (int attempt = 0; ; ++attempt)
        {
            using var request = new HttpRequestMessage(new HttpMethod(route.Method), new Uri(origin, path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Headers.Add("Api-Version", Routes.Version);
            request.Headers.UserAgent.ParseAdd($"platform-dotnet/0.2.0 (.NET {Environment.Version})");
            request.Headers.Accept.ParseAdd("application/json, application/problem+json");
            if (body != null)
            {
                request.Headers.Add("Idempotency-Key", writeKey);
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }
            var delay = TimeSpan.FromMilliseconds(500 << attempt);
            try
            {
                using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                var status = (int)response.StatusCode;
                var raw = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                JsonElement data = default;
                try { data = JsonSerializer.Deserialize<JsonElement>(raw); }
                catch (JsonException) { /* Some gateways respond with HTML. */ }
                if (response.IsSuccessStatusCode)
                {
                    if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("ok", out var ok)
                        || ok.ValueKind != JsonValueKind.True || !data.TryGetProperty("operation", out var op)
                        || op.ToString() != operation || !data.TryGetProperty("data", out var result))
                        throw new ApiException(status, "invalid_response", writeKey);
                    if (operation == "contacts.create" && fields.ContainsKey("properties")
                        && (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("properties", out var props)
                            || props.ValueKind != JsonValueKind.Object))
                        throw new ApiException(status, "missing_properties", writeKey, "Server did not return contact properties");
                    return result;
                }

                var header = response.Headers.RetryAfter;
                var wait = header?.Delta ?? (header?.Date - DateTimeOffset.UtcNow);
                if (wait.HasValue) delay = wait.Value > TimeSpan.Zero ? wait.Value : TimeSpan.Zero;
                if (attempt == 2 || (status != 429 && status < 500) || delay.TotalSeconds > 30)
                {
                    string? Field(string name) => data.ValueKind == JsonValueKind.Object
                        && data.TryGetProperty(name, out var value) ? value.ToString() : null;
                    throw new ApiException(status, Field("code") ?? "http_error", writeKey, Field("detail"), wait);
                }
            }
            catch (Exception e) when ((e is HttpRequestException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
            {
                if (attempt == 2) throw new ApiException(0, "connection_error", writeKey, cause: e);
            }
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }
}
