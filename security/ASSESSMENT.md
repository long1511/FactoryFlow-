# Security assessment: FactoryFlow (self-assessment)

| Field | Value |
| --- | --- |
| Target | FactoryFlow: ASP.NET Core 8 API, Next.js web, PostgreSQL, Redis, Docker images, Kubernetes manifests |
| Type | Grey-box: source code review + automated scans + manual / scripted API testing on a local stack |
| Scope | Own project, local / CI environments only |
| Standards | OWASP Top 10 (2021), OWASP API Security Top 10 (2023), CVSS 3.1 |
| Status | All findings fixed and retested, except FF-SEC-06 (accepted risk) |

## Method

1. **Secret scanning**: gitleaks on the full Git history.
2. **SAST**: Semgrep rulesets `p/csharp`, `p/typescript`, `p/secrets`, `p/owasp-top-ten`.
3. **SCA**: `npm audit`, `dotnet list package --vulnerable --include-transitive`, Trivy on the repo and on both images.
4. **DAST**: OWASP ZAP baseline against the running stack.
5. **API testing**: `security/api_security.py` (14 black-box checks mapped to the OWASP API Top 10) plus xUnit
   regression tests in `backend/tests/FactoryFlow.Tests/SecurityTests.cs`.

Everything runs in `.github/workflows/security.yml` on every push and weekly, so a fixed finding cannot come back silently.

## Findings

| ID | Title | Severity | Status |
| --- | --- | --- | --- |
| FF-SEC-01 | Next.js 14.2.18 with known critical advisories | Critical | Fixed |
| FF-SEC-02 | Vulnerable PostCSS bundled with Next.js | High | Fixed |
| FF-SEC-03 | Vulnerable SQLite native library (SQLitePCLRaw 2.1.6) | High | Fixed |
| FF-SEC-04 | Missing security headers, stack disclosed in headers | Medium (4.3) | Fixed |
| FF-SEC-05 | Container images with fixable HIGH OS / runtime CVEs | High | Fixed |
| FF-SEC-06 | CSP allows `'unsafe-inline'` scripts | Low | Accepted |
| FF-SEC-07 | Security headers dropped on error responses | Low (3.1) | Fixed |
| FF-SEC-08 | Login throttle bypass with a spoofed `X-Forwarded-For` | Medium (5.3) | Fixed |

### FF-SEC-01: Next.js 14.2.18 with known critical advisories

- **Evidence:** `npm audit --omit=dev` reported `next <=16.3.0-preview.10` as critical, incl. GHSA-f82v-jwr5-mffw
  (authorization bypass in middleware), GHSA-2464-fhr4-w9xw / GHSA-2xp9-vwfh-vxw4 (RCE in image optimisation),
  GHSA-p3m5-59mp-jv5r (DoS with Server Actions). Upgrading inside 14.2.x (14.2.35) did not clear them.
- **Impact:** depending on features used, request smuggling past middleware checks, remote code execution or DoS.
- **Fix:** upgraded to Next.js 16.5.3 + React 19; migrated ESLint to the flat config required by Next 16;
  fixed the new `react-hooks/set-state-in-effect` lint error.
- **Retest:** `npm audit --omit=dev` → 0 vulnerabilities; build, typecheck, tests and smoke tests green.

### FF-SEC-02: Vulnerable PostCSS bundled with Next.js

- **Evidence:** `postcss <=8.5.22` (GHSA-qx2v-qp2m-jg93 XSS in stringify output; GHSA-6g55-p6wh-862q and related
  arbitrary `.map` file read through `sourceMappingURL`).
- **Fix / retest:** removed by the Next.js upgrade (FF-SEC-01); `npm audit` clean.

### FF-SEC-03: Vulnerable SQLite native library

- **Evidence:** `dotnet list package --vulnerable` → `SQLitePCLRaw.lib.e_sqlite3 2.1.6` (GHSA-2m69-gcr7-jv3q), pulled in by
  EF Core SQLite (used for local runs and tests). 2.1.11 was still affected.
- **Fix:** pinned `SQLitePCLRaw.bundle_e_sqlite3 2.1.14`.
- **Retest:** "no vulnerable packages" for both projects; enforced in CI.

### FF-SEC-04: Missing security headers, stack disclosed in headers

- **Evidence:** responses had `X-Powered-By: Next.js` and `Server: Kestrel`, no `Content-Security-Policy`,
  `X-Content-Type-Options` or framing protection (also reported by ZAP baseline).
- **Impact:** clickjacking of authenticated pages, MIME sniffing, easier fingerprinting.
  CVSS 3.1 `AV:N/AC:L/PR:N/UI:R/S:U/C:N/I:L/A:N` = 4.3.
- **Fix:** Next.js: `poweredByHeader: false`, CSP with `frame-ancestors 'none'`, `X-Frame-Options: DENY`, `nosniff`,
  `Referrer-Policy`, `Permissions-Policy`. API: `AddServerHeader = false`, `nosniff`, `DENY`, `no-referrer`, `Cache-Control: no-store`.
- **Retest:** API checks "API8 ..." pass; xUnit `Api_responses_carry_security_headers`.

### FF-SEC-05: Container images with fixable HIGH OS / runtime CVEs

- **Evidence (Trivy, HIGH/CRITICAL with a fix available):**
  - API image on `aspnet:8.0` (Debian 12): libc6 (CVE-2026-136270), libpam (CVE-2025-6020), util-linux libs (CVE-2026-53613).
  - `aspnet:8.0-noble-chiseled` still shipped an unpatched libc6; `aspnet:8.0-alpine` shipped unpatched libssl3/libcrypto3 and busybox.
  - Web image on `node:20-alpine` (Node 20 is end of life): 58 findings, mostly in OS packages and the bundled npm.
- **Fix:** API on `aspnet:8.0-alpine` + `apk upgrade` at build time; web on `node:24-alpine` + `apk upgrade`, with
  npm, corepack and yarn removed from the runtime image (the standalone server never uses them). Both run as non-root.
- **Retest:** Trivy → 0 fixable HIGH/CRITICAL in both images; the weekly scheduled run catches new CVEs.

### FF-SEC-06: CSP allows `'unsafe-inline'` scripts (accepted risk)

- **Reason:** Next.js bootstraps with inline scripts. A nonce-based CSP needs middleware on every request.
- **Mitigation:** React escapes output by default, no `dangerouslySetInnerHTML`, `object-src 'none'`, `base-uri 'self'`.
- **Plan:** move to nonce-based CSP. Related: the JWT is kept in `localStorage`; an XSS would expose it.
  Moving it to an `HttpOnly` cookie (with CSRF protection) is the follow-up.

### FF-SEC-07: Security headers dropped on error responses

- **Evidence:** `api_security.py` "API8 API sends nosniff" failed on `GET /api/production-orders/NOPE` (404):
  the exception handler clears response headers before writing ProblemDetails, wiping headers set earlier.
- **Impact:** low; error bodies are JSON. CVSS 3.1 `AV:N/AC:H/PR:N/UI:R/S:U/C:N/I:L/A:N` = 3.1.
- **Fix:** headers are added in `Response.OnStarting`, i.e. just before the response is sent, whatever path produced it.
- **Retest:** check passes; xUnit `Error_responses_keep_security_headers`.

### FF-SEC-08: Login throttle bypass with a spoofed `X-Forwarded-For` (OWASP API4 / API2)

- **Evidence:** 12 wrong-password logins for the same account, each with a different `X-Forwarded-For`,
  all returned 401, never 429.
- **Root cause:** the API trusts the right-most `X-Forwarded-For` entry from its proxy, but Next.js forwards the
  client's header unchanged, so every request looked like a new IP to the per-IP limiter.
- **Impact:** unlimited password guessing against one account. CVSS 3.1 `AV:N/AC:L/PR:N/UI:N/S:U/C:L/I:N/A:N` = 5.3.
- **Fix:** per-account throttle: after 5 failures in 15 minutes the account answers 429 even for the right password,
  applied to unknown emails too (no account enumeration). The per-IP limiter stays as a second layer; in production the
  ingress must overwrite `X-Forwarded-For`.
- **Retest:** "API4 brute force on one account blocked despite spoofed X-Forwarded-For" passes; xUnit
  `Account_is_throttled_after_repeated_failures_even_from_other_ips`.
- **Residual risk:** an attacker can deliberately lock a known account for 15 minutes; acceptable for an internal tool,
  CAPTCHA / alerting would be next.

## Checks that passed first time

- gitleaks: no secrets in history. Semgrep: no ERROR-level findings.
- Broken authentication: no token, `alg: none`, edited role claim with the old signature → 401; same error for unknown
  user and wrong password.
- BFLA: operator cannot adjust stock or create orders; planner cannot report production → 403.
- Mass assignment: extra `stock` / `id` fields on create are ignored.
- Error handling: ProblemDetails without stack traces; Swagger not exposed in production.
