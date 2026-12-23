using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmailsUnlimited;

public sealed class ContactInput
{
    public ContactInput(string email) => Email = email;
    [JsonPropertyName("email")] public string Email { get; }
    [JsonPropertyName("first_name")] public string? FirstName { get; set; }
    [JsonPropertyName("last_name")] public string? LastName { get; set; }
    [JsonPropertyName("country")] public string? Country { get; set; }
    [JsonPropertyName("tags")] public string[]? Tags { get; set; }
    [JsonPropertyName("signup_source")] public string? SignupSource { get; set; }
    [JsonPropertyName("email_consent_status")] public string? EmailConsentStatus { get; set; }
    [JsonPropertyName("properties")] public IDictionary<string, object?>? Properties { get; set; }
    [JsonIgnore] public string? IdempotencyKey { get; set; }
}

public sealed class Contacts
{
    private static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private readonly Client client;
    internal Contacts(Client client) => this.client = client;

    public Task<JsonElement> UpsertAsync(ContactInput input, CancellationToken cancellationToken = default) =>
        client.CallAsync("contacts.create", JsonSerializer.SerializeToElement(input, Options), input.IdempotencyKey, cancellationToken);

    public async Task<List<JsonElement>> UpsertManyAsync(IEnumerable<ContactInput> inputs, CancellationToken cancellationToken = default)
    {
        var results = new List<JsonElement>();
        foreach (var input in inputs)
            results.Add(await UpsertAsync(input, cancellationToken).ConfigureAwait(false));
        return results;
    }

    public async Task<JsonElement> ListAsync(int page = 1, int limit = 50, string? tag = null,
        string? filter = null, string? q = null, CancellationToken cancellationToken = default)
    {
        if (page < 1 || page > 1_000_000) throw new ArgumentOutOfRangeException(nameof(page));
        if (limit < 1 || limit > 250) throw new ArgumentOutOfRangeException(nameof(limit));
        var rows = await client.CallAsync("contacts.list", new { page, limit, tag, filter, q },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (rows.ValueKind != JsonValueKind.Array) throw new ApiException(200, "invalid_response", null);
        return rows;
    }

    public async IAsyncEnumerable<JsonElement> EachAsync(int page = 1, int limit = 50, string? tag = null,
        string? filter = null, string? q = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var rows = await ListAsync(page++, limit, tag, filter, q, cancellationToken).ConfigureAwait(false);
            foreach (var row in rows.EnumerateArray()) yield return row;
            if (rows.GetArrayLength() < limit) yield break;
        }
    }
}
