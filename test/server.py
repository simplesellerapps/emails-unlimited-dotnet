"""Loopback API fixture for the SDK contact contract. No credentials or external calls."""
import json
import re
import sys
from collections import defaultdict
from http.server import BaseHTTPRequestHandler, HTTPServer
from urllib.parse import parse_qs, urlsplit

calls = defaultdict(list)
pagination = defaultdict(list)
writes = defaultdict(dict)
expected = ["robin", "retry", "retry", "retry", "second", "page1", "page2", "campaign", "invalid", "legacy"]


class Handler(BaseHTTPRequestHandler):
    def reply(self, status, obj):
        body = json.dumps(obj).encode()
        self.send_response(status)
        # This HTTP/1.0 fixture serves one request per socket. An immediate retry
        # must not reuse the connection while the server is closing it.
        self.send_header("Connection", "close")
        self.send_header("Content-Type", "application/problem+json" if status >= 400 else "application/json")
        self.send_header("Content-Length", str(len(body)))
        if status == 429:
            self.send_header("Retry-After", "0")
        self.end_headers()
        self.wfile.write(body)

    def success(self, operation, data):
        self.reply(201 if self.command == "POST" else 200, {"ok": True, "operation": operation, "data": data})

    def do_GET(self):
        url = urlsplit(self.path)
        if url.path.startswith("/check/"):
            lang = url.path.split("/")[-1]
            self.reply(200 if calls[lang] == expected else 400, calls[lang] + pagination[lang])
            return
        try:
            self.dispatch(url)
        except (AssertionError, KeyError, ValueError) as exc:
            print("Contract mismatch", self.command, url.path, exc, flush=True)
            self.reply(400, {"code": "contract_mismatch"})

    do_POST = do_GET

    def dispatch(self, url):
        match = re.fullmatch(r"platform-(\w+)/\d+\.\d+\.\d+ \(.+\)", self.headers.get("User-Agent", ""))
        assert match, "SDK user agent"
        lang = match.group(1)
        assert self.headers["Authorization"] == "Bearer sk_test_example", "Authorization"
        assert self.headers["Api-Version"] == "2026-12-01", "API version"
        key = self.headers.get("Idempotency-Key")
        if self.command == "GET":
            assert not key, "write key on GET"
            if url.path == "/v1/campaigns/cmp_42":
                assert not url.query
                calls[lang].append("campaign")
                return self.success("campaigns.get", {"id": "cmp_42"})
            query = parse_qs(url.query)
            page = int(query["page"][0])
            assert url.path == "/v1/contacts" and query["limit"] == ["1"]
            if query["tag"] == ["multiple"]:
                assert page in (1, 2, 3), "pagination never stopped"
                pagination[lang].append(f"multiple{page}")
                return self.success("contacts.list", [{"id": f"ct_{page}"}] if page <= 2 else [])
            assert query["tag"] == ["trial & vip"]
            assert page in (1, 2), "pagination never stopped"
            calls[lang].append(f"page{page}")
            return self.success("contacts.list", [{"id": "ct_1"}] if page == 1 else [])

        assert url.path == "/v1/contacts" and key and self.headers.get_content_type() == "application/json"
        raw = self.rfile.read(int(self.headers["Content-Length"]))
        row = json.loads(raw)
        name = row["email"].split("@")[0]
        assert name in {"robin", "retry", "second", "invalid", "legacy"}
        assert "email_consent_status" not in row, "unexpected opt-in"
        assert "idempotency_key" not in row, "key belongs in header"
        if name == "robin":
            assert row["first_name"] == "Robin" and row["tags"] == ["trial"]
            assert row.get("properties") == {"plan": "premium", "loyalty_points": 150, "is_vip": True,
                                             "renewal_date": "2027-12-01"}, "custom field quickstart"
        if name == "retry":
            assert key == "job-1", "caller-provided key"
            assert row.get("properties") == {"plan": None, "is_vip": False, "interests": ["art", "music"],
                                             "profile": {"count": 0}}, "preserve nulls, arrays, objects and false"
        if name == "second":
            assert "properties" not in row, "omit unchanged properties"
        assert writes[lang].setdefault(key, raw) == raw, "key reused with a different body"
        calls[lang].append(name)
        if name == "retry" and calls[lang].count(name) <= 2:
            return self.reply(503 if calls[lang].count(name) == 1 else 429, {"code": "busy"})
        if name == "invalid":
            return self.reply(422, {"code": "validation_failed", "detail": "Invalid email"})
        if name == "legacy":
            assert row["properties"]["plan"] == "trial"
            return self.success("contacts.create", {"id": "ct_legacy"})
        saved = {k: v for k, v in row.get("properties", {}).items() if v is not None}
        self.success("contacts.create", {"id": "ct_" + name, "email": row["email"], "sendable": False, "properties": saved})


if __name__ == "__main__":
    if len(sys.argv) == 1:
        HTTPServer(("127.0.0.1", 18444), Handler).serve_forever()
    else:
        from urllib.request import urlopen
        with urlopen("http://127.0.0.1:18444/check/" + sys.argv[1]) as response:
            print("SDK", sys.argv[1], "passed", len(json.load(response)), "requests")
