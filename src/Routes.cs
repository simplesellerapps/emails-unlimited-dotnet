// Generated from the Emailing Unlimited OpenAPI document.
namespace EmailsUnlimited;

internal static class Routes
{
    internal const string Version = "2026-12-01";
    internal static readonly Dictionary<string, (string Method, string Path)> All = new()
    {
        ["approvals.list"] = ("GET", "/v1/approvals"),
        ["billing.estimate"] = ("POST", "/v1/billing/estimate"),
        ["billing.overview"] = ("GET", "/v1/billing/overview"),
        ["campaigns.confirm_send"] = ("POST", "/v1/campaigns/{id}/confirm_send"),
        ["campaigns.create"] = ("POST", "/v1/campaigns"),
        ["campaigns.get"] = ("GET", "/v1/campaigns/{id}"),
        ["campaigns.list"] = ("GET", "/v1/campaigns"),
        ["campaigns.pause"] = ("POST", "/v1/campaigns/{id}/pause"),
        ["campaigns.prepare_send"] = ("POST", "/v1/campaigns/{id}/prepare_send"),
        ["contacts.create"] = ("POST", "/v1/contacts"),
        ["contacts.list"] = ("GET", "/v1/contacts"),
        ["contacts.suppress"] = ("POST", "/v1/suppressions"),
        ["domains.create"] = ("POST", "/v1/domains"),
        ["domains.list"] = ("GET", "/v1/domains"),
        ["flows.create"] = ("POST", "/v1/flows"),
        ["flows.list"] = ("GET", "/v1/flows"),
        ["flows.set_status"] = ("POST", "/v1/flows/{id}/status"),
        ["forms.list"] = ("GET", "/v1/forms"),
        ["lists.create"] = ("POST", "/v1/lists"),
        ["lists.list"] = ("GET", "/v1/lists"),
        ["messages.send"] = ("POST", "/v1/messages"),
        ["reports.campaign"] = ("GET", "/v1/reports/campaigns/{id}"),
        ["reports.overview"] = ("GET", "/v1/reports/overview"),
        ["segments.evaluate"] = ("POST", "/v1/segments/evaluate"),
        ["segments.generate"] = ("POST", "/v1/segments/generate"),
        ["segments.list"] = ("GET", "/v1/segments"),
        ["sentinel.status"] = ("GET", "/v1/trust/sentinel"),
        ["suppressions.list"] = ("GET", "/v1/suppressions"),
        ["templates.create"] = ("POST", "/v1/templates"),
        ["templates.list"] = ("GET", "/v1/templates"),
        ["webhooks.list"] = ("GET", "/v1/webhooks"),
    };
}
