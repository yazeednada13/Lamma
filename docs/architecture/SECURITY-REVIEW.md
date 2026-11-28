# Security Review — Phase 12-I (12.A1, 2026-11-28)

Scope: the ASP.NET Core API as merged after Phase 11 (every controller, the pipeline, Identity, tenancy, files, emails, the admin area). Method: code review of each area below, plus tests that lock the results in (`tests/Lamma.Api.IntegrationTests/SecurityTests.cs`). Severity is for a small V1 SaaS on the public internet.

## 1. Findings and fixes
| # | Finding | Severity | Status |
|---|---|---|---|
| S-1 | The request log wrote the **raw path**, so `/public/invitations/{token}` put live invitation tokens into the logs | Medium | **Fixed:** the log and the error log write the route **pattern** (`.../invitations/{token}`) and the trace id, never the path or query (test) |
| S-2 | **No security response headers** (`nosniff`, framing, referrer, CSP, permissions) | Medium | **Fixed:** one middleware adds them to every response, errors included (12.A2, test) |
| S-3 | Data Protection keys were **not persisted**: a restart or a second instance logged everyone out and broke CSRF tokens | Medium (ops) | **Fixed:** `DataProtection:KeysPath` (D-188), app name `Lamma` (test: another instance reading the folder opens what this one protected) |
| S-4 | **No forwarded-headers setup**: behind a proxy every request looks like the proxy's IP (per-IP rate limits become global) and HTTPS is not detected | Medium (prod) | **Fixed:** `ForwardedHeaders:KnownProxies/KnownNetworks`; only listed proxies are trusted, and with none listed the middleware is off (test) |
| S-5 | `change-password` had **no rate limit** (a hijacked session could try passwords) | Low | **Fixed:** the sensitive policy (5/min per IP) |
| S-6 | Kestrel accepted **30 MB bodies** on every endpoint | Low | **Fixed:** 1 MB by default; the two upload actions keep their explicit limits (6 MB image, 5 MB + 64 KB proof) |
| S-7 | `Server: Kestrel` banner | Info | **Fixed:** removed |
| S-8 | The auth cookie was **re-issued on every response** (security stamp checked every request), so every response carried `Set-Cookie` and `no-store` | Low (perf) | **Fixed:** the stamp is still checked every request, but a passing check no longer renews the cookie; sliding renewal unchanged. A password change still ends other sessions at once (test) |
| S-9 | `/health` could not tell whether the app reaches its database | Ops | **Fixed:** `/health` (liveness, no checks) and `/health/ready` (database, 3 s timeout, no details) |

## 2. Reviewed and kept (no change needed)
- **Access per endpoint:** every action is classified by a test: business data needs a business (`RequireBusiness`), the admin area needs `PlatformAdmin`, sign-in/account/onboarding need a signed-in user, and the anonymous set is fixed to 8 actions (antiforgery, login, sign-up, register, forgot and reset password, the public form, the invitation check). Owners get 403 on the admin API and the admin gets 403 on business data (test).
- **Tenancy:** global query filters on `IBusinessOwned`, the `TenancyInterceptor` refuses cross-tenant writes, the business is resolved on the server; another business's ids answer 404 (feature tests since Phase 2). Billing rows are platform-level by design (P-027) and owner code filters them explicitly.
- **CSRF:** every unsafe request needs `X-XSRF-TOKEN`, and a browser `Origin`/`Referer` must be an allowed origin. The antiforgery cookie is `HttpOnly`, `Secure`, `SameSite=Strict`.
- **Auth cookie:** `HttpOnly`, `Secure`, `SameSite=Lax`, 14 days sliding; 401/403 as ProblemDetails, never redirects.
- **Passwords and lockout:** 8+ characters with a letter and a digit; 5 failed logins lock for 15 minutes; reset tokens last 1 hour; a reset or change ends other sessions.
- **No account enumeration:** forgot-password answers the same whether the email exists; login errors are generic; the public form answers 202 for every valid input; open sign-up is closed (404, invite-only, D-160).
- **Invitations:** 256-bit random tokens stored as SHA-256, single use, 72 hours, bound to the email.
- **Files:** product images and payment proofs are checked by content (magic bytes) and size, stored outside the web root, served only to their business (and proofs to the admin), proofs as attachments.
- **Errors:** ProblemDetails with a code and the trace id; no exception text or stack trace leaves the server (test with a deliberate exception).
- **Validation:** FluentValidation on every request body; page sizes capped at 100; string lengths match the columns.
- **Idempotency:** every money and stock change needs an `Idempotency-Key` (per business; the admin uses its audit row, P-028).
- **Secrets:** the admin email, SMTP credentials and connection strings come from user-secrets or environment variables, never the repo.
- **CORS:** explicit origins with credentials, an explicit header list, no wildcard.

## 3. Accepted or moved to 12-II
| Item | Decision |
|---|---|
| `AllowedHosts` is `*` | Set to the real domain in the production config (12-II, with OQ-092) |
| Keys are stored unencrypted at rest (framework warning) | The keys folder must be readable only by the app's account; on a Windows host add `ProtectKeysWithDpapi()` (built-in). Decide with the host (12-II, OQ-086) |
| The frontend's own CSP | Set by the frontend host in 12-II and tested before launch |
| One security-stamp read per request | Accepted for V1 (immediate sign-out after a password change is worth it) |
| The order-number counter uses the same MERGE pattern as the old categories code | It runs inside the order transaction, one row per business; no failure seen in any run. Watched in production logs; same fix available if it ever appears |
| Error monitoring service | Not in V1 (D-189); structured host logs instead |
