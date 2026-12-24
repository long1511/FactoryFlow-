#!/usr/bin/env python3
"""Black-box API security checks against a running FactoryFlow (through the web proxy).

    python3 security/api_security.py http://localhost:3000

Each check maps to OWASP API Security Top 10 (2023). Exit code 1 if any check fails.
Only run against environments you own.
"""
import base64
import json
import sys
import urllib.error
import urllib.request

BASE = sys.argv[1].rstrip("/") if len(sys.argv) > 1 else "http://localhost:3000"
results: list[tuple[str, bool, str]] = []


def call(method, path, body=None, token=None, headers=None):
    req = urllib.request.Request(BASE + path, method=method)
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", f"Bearer {token}")
    for k, v in (headers or {}).items():
        req.add_header(k, v)
    data = json.dumps(body).encode() if body is not None else None
    try:
        with urllib.request.urlopen(req, data, timeout=15) as res:
            return res.status, res.headers, res.read().decode()
    except urllib.error.HTTPError as err:
        return err.code, err.headers, err.read().decode()


def check(name, ok, detail=""):
    results.append((name, ok, detail))


def login(role):
    status, _, body = call("POST", "/api/auth/login", {"email": f"{role}@factoryflow.test", "password": "password123"})
    assert status == 200, f"login {role}: {status}"
    return json.loads(body)["accessToken"]


def b64(obj):
    return base64.urlsafe_b64encode(json.dumps(obj, separators=(",", ":")).encode()).rstrip(b"=").decode()


planner, operator = login("planner"), login("operator")

# API2 Broken Authentication
check("API2 no token -> 401", call("GET", "/api/materials")[0] == 401)
h, p, s = operator.split(".")
claims = json.loads(base64.urlsafe_b64decode(p + "=" * (-len(p) % 4)))
role_key = next(k for k in claims if k.endswith("/role"))
check("API2 alg=none token -> 401", call("GET", "/api/materials", token=f"{b64({'alg': 'none', 'typ': 'JWT'})}.{b64({**claims, role_key: 'Admin'})}.")[0] == 401)
check("API2 role claim edited, old signature -> 401", call("GET", "/api/materials", token=f"{h}.{b64({**claims, role_key: 'Admin'})}.{s}")[0] == 401)
bad_login = call("POST", "/api/auth/login", {"email": "planner@factoryflow.test", "password": "wrong-password"})
ghost_login = call("POST", "/api/auth/login", {"email": "nobody@factoryflow.test", "password": "wrong-password"})
check("API2 same error for unknown user and wrong password", bad_login[0] == ghost_login[0] == 401 and json.loads(bad_login[2])["title"] == json.loads(ghost_login[2])["title"])

# API5 Broken Function Level Authorization
check("API5 operator cannot adjust stock (admin only)", call("POST", "/api/materials/1/adjustments", {"newStock": 0, "reason": "bfla test"}, operator)[0] == 403)
check("API5 operator cannot create production orders", call("POST", "/api/production-orders", {"productId": 1, "quantity": 1, "dueDate": "2099-01-01"}, operator)[0] == 403)
check("API5 planner cannot complete orders (shop floor only)", call("POST", "/api/production-orders/ANY/complete", {"producedQuantity": 1, "scrapQuantity": 0}, planner)[0] == 403)

# API3 Broken Object Property Level Authorization / mass assignment
status, _, body = call("POST", "/api/materials", {"code": "MAT-SEC", "name": "Sec", "unit": "pc", "minStock": 1, "stock": 999999, "id": 1}, planner)
check("API3 extra properties (stock, id) are ignored on create", status == 201 and json.loads(body)["stock"] == 0, f"status {status}")

# API8 Security Misconfiguration
status, headers, body = call("GET", "/api/production-orders/NOPE", token=planner)
check("API8 404 is ProblemDetails without stack trace", status == 404 and "   at " not in body and "Exception" not in body)
check("API8 API sends nosniff", headers.get("X-Content-Type-Options") == "nosniff")
check("API8 server stack not advertised", "Kestrel" not in (headers.get("Server") or "") and not headers.get("X-Powered-By"))
status, headers, _ = call("GET", "/login")
check("API8 web sends CSP with frame-ancestors 'none'", "frame-ancestors 'none'" in (headers.get("Content-Security-Policy") or ""))
check("API8 swagger not exposed in production", call("GET", "/swagger/index.html")[0] in (404, 401))

# API4 Unrestricted Resource Consumption: login rate limit, not bypassable with a spoofed X-Forwarded-For
codes = [call("POST", "/api/auth/login", {"email": "rate@factoryflow.test", "password": "x" * 8}, headers={"X-Forwarded-For": f"203.0.113.{i}"})[0] for i in range(12)]
check("API4 brute force on one account blocked despite spoofed X-Forwarded-For", 429 in codes[:7], f"codes {codes}")

width = max(len(n) for n, _, _ in results)
import os
gha = os.getenv("GITHUB_ACTIONS") == "true"
for name, ok, detail in results:
    print(f"{'PASS' if ok else 'FAIL'}  {name.ljust(width)}  {detail}")
    if gha and not ok:
        print(f"::error::FAIL {name} {detail}")
failed = [n for n, ok, _ in results if not ok]
print(f"\n{len(results) - len(failed)}/{len(results)} checks passed")
sys.exit(1 if failed else 0)
