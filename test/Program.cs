using EmailsUnlimited;

var client = new Client("sk_test_example", "http://127.0.0.1:18444");
var rows = await client.Contacts.UpsertManyAsync([
    new ContactInput("retry@example.org") {
        IdempotencyKey = "job-1",
        Properties = new Dictionary<string, object?> {
            ["plan"] = null, ["is_vip"] = false,
            ["interests"] = new[] { "art", "music" }, ["profile"] = new { count = 0 }
        }
    },
    new ContactInput("second@example.org")
]);
if (!rows.Select(r => r.GetProperty("id").GetString()).SequenceEqual(["ct_retry", "ct_second"]))
    throw new Exception("Wrong bulk result");
if (rows[0].GetProperty("properties").GetProperty("is_vip").GetBoolean()) throw new Exception("Wrong properties");
var ids = new List<string?>();
await foreach (var row in client.Contacts.EachAsync(tag: "trial & vip", limit: 1))
    ids.Add(row.GetProperty("id").GetString());
if (!ids.SequenceEqual(["ct_1"])) throw new Exception("Wrong page");
var campaign = await client.CallAsync("campaigns.get", new { id = "cmp_42" });
if (campaign.GetProperty("id").GetString() != "cmp_42") throw new Exception("Wrong ID");
try
{
    await client.Contacts.UpsertAsync(new ContactInput("invalid"));
    throw new Exception("Expected a validation error");
}
catch (ApiException ex) when (ex.Status == 422 && ex.Code == "validation_failed" && ex.IdempotencyKey != null) { }
try
{
    await client.Contacts.UpsertAsync(new ContactInput("legacy@example.org") {
        Properties = new Dictionary<string, object?> { ["plan"] = "trial" }
    });
    throw new Exception("Expected an unsupported properties error");
}
catch (ApiException ex) when (ex.Code == "missing_properties" && ex.IdempotencyKey != null) { }
