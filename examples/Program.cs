using EmailsUnlimited;

var client = new Client();
var contact = await client.Contacts.UpsertAsync(new ContactInput("robin@example.org")
{
    FirstName = "Robin",
    Tags = ["trial"],
    Properties = new Dictionary<string, object?>
    {
        ["plan"] = "premium", ["loyalty_points"] = 150,
        ["is_vip"] = true, ["renewal_date"] = "2027-12-01"
    }
});
Console.WriteLine(contact.GetProperty("id").GetString());
