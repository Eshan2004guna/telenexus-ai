"""Smoke test for the isolated Docker demo. Does not disclose tokens or passwords."""
import json
import os
import urllib.error
import urllib.request

BASE = "http://localhost:8080"


def request(path, method="GET", data=None, access=None):
    headers = {"Accept": "application/json"}
    body = None
    if data is not None:
        headers["Content-Type"] = "application/json"
        body = json.dumps(data).encode()
    if access:
        headers["Authorization"] = f"Bearer {access}"
    req = urllib.request.Request(BASE + path, data=body, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=15) as response:
            return response.status, response.headers, response.read()
    except urllib.error.HTTPError as error:
        return error.code, error.headers, error.read()


def check(condition, label):
    if not condition:
        raise AssertionError(label)
    print(f"PASS: {label}")


status, headers, body = request("/settings")
check(status == 200 and "text/html" in headers.get("Content-Type", "") and b'id="root"' in body, "SPA deep link")
status, headers, body = request("/api/nonexistent-smoke-route")
check(status == 404 and b'id="root"' not in body, "Unknown API does not fall back to SPA")
check(request("/api/towers")[0] == 401, "Anonymous tower request rejected")
status, headers, body = request("/api/auth/login", "POST", {
    "email": os.environ["IdentityBootstrap__Email"],
    "password": os.environ["IdentityBootstrap__Password"],
})
check(status == 200, "Administrator login")
session = json.loads(body)
access = session["accessToken"]
try:
    check("SystemAdministrator" in session["user"]["roles"], "Administrator role")
    check(request("/api/settings/system", access=access)[0] == 200, "Authenticated configuration")
    check(request("/api/towers", access=access)[0] == 200, "Authenticated tower directory")
finally:
    check(request("/api/auth/logout", "POST", access=access)[0] == 204, "Session revoked")
check(request("/api/auth/me", access=access)[0] == 401, "Revoked access rejected")
