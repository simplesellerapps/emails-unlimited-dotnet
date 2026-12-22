using EmailsUnlimited;

var client = new Client();
var contact = await client.Contacts.UpsertAsync(new ContactInput("robin@example.org")
{
    FirstName = "Robin",
    Tags = ["trial"]
});
Console.WriteLine(contact.GetProperty("id").GetString());
