# Phase 2 — Authentication & shop creation: final report

Date: 2026-12-17. Scope: brief "PHASE 2 — AUTHENTICATION & SHOP CREATION" (§1–§13).
Details of how everything works: `docs/authentication.md`. Decisions: CLAUDE.md D17, D18, D19.

## 1. Deliverables (brief §13)

| # | Deliverable | Status | Where |
|---|---|---|---|
| 1 | Registration workflow | Done — 3 steps, no account before verification (D18), no role dropdown | `Features/Auth/Registration`, `/register` |
| 2 | Email/SMS verification | Done — 6-digit code, hashed, 10 min, 5 attempts, resend after 60 s (5 per 24 h) | `PendingRegistration`, `RegisterVerifyPage` |
| 3 | Shop creation | Done — account + shop + Owner + trial in one transaction; subdomain rules and reserved names | `CompleteRegistration.cs` |
| 4 | Trial subscription | Done — 14 days, created at shop creation (D7) | `Subscription.StartTrial` |
| 5 | Login and JWT | Done — email or phone; 15-min access token; same error for every failure; lockout after 5 failures | `Login.cs`, `JwtAccessTokenService` |
| 6 | Refresh-token rotation | Done — HttpOnly cookie, hash stored, rotated on each use, reuse revokes every session | `RefreshTokenService` |
| 7 | Logout | Done — session revoked, cookie deleted, frontend cache cleared | `LogoutCommand`, `SignOutButton` |
| 8 | Password recovery | Done — email link (1 h, single use) or SMS code (D17); no enumeration; sessions closed; account unlocked | `Features/Auth/PasswordReset` |
| 9 | RBAC and permission policies | Done — 5 roles, 22 permissions in code (D11), `RequirePermission(...)`, SuperAdmin policy | `PermissionAuthorization.cs` |
| 10 | Tenant-aware authorization | Done — role reloaded per request from the current shop; client-sent shop ids ignored; Super Admin support access (D19) | `TenantResolver`, `TenantResolutionMiddleware` |
| 11 | Authentication frontend pages | Done — sign-up ×3, login, forgot password, reset password; Figma layout and animated illustration | `E-commerce_app/src/features/auth` |
| 12 | API integration | Done — central API client, in-memory session, single-flight refresh (also across tabs), protected/public routes | `api-client.ts`, `features/auth/session` |
| 13 | Tests | See §2 | |
| 14 | Security validation | See §3 | |
| 15 | Documentation | Updated — `authentication.md` (new), `getting-started.md`, `database.md`, `multi-tenancy.md`, frontend `README.md` | `docs/` |
| 16 | Remaining issues & decisions | See §4 | |

Audit logging (brief §11) is done as well: sign-up, verification, account/shop creation, Owner membership,
login success/failure, lockout, token reuse, sessions revoked, password reset, Super Admin access.

Database changes in Phase 2: migrations `AddPendingRegistrations` and `AddPasswordResetCodes`
(new tables only; nothing existing was changed or deleted), both applied to `tunishop_dev`.

## 2. Test results

| Suite | Result | Run by |
|---|---|---|
| Frontend (Vitest): 9 files, **51 tests** | **51 passed**; TypeScript, ESLint, production build OK | Claude, on a copy of the frontend, 2026-12-17 |
| Backend (NUnit): domain, application, integration on PostgreSQL `tunishop_tests` | **all passed** at the last run (290 tests); **291** expected with the logging test added afterwards | you, 2026-12-17 — final run: see below |
| Manual end-to-end | sign-up with code, shop creation, logout/login, password reset by link: **worked** | you, 2026-12-17 |

Final run to record here:
```powershell
# -E-commerce-backend
dotnet test CleanArchitecture.slnx
# E-commerce_app
npm test; npm run lint
```

## 3. Security validation

| Requirement (brief) | How it is met | Proof (tests) |
|---|---|---|
| Passwords hashed, never logged | ASP.NET Identity hasher; request bodies never logged | `SensitiveLoggingTests`, `AuditLogApiTests.No_password_code_or_token_is_ever_written_to_the_audit_log` |
| Codes and refresh tokens stored as hashes only | HMAC (codes), SHA-256 (tickets, refresh tokens) | `RegistrationApiTests`, `PasswordResetApiTests`, `RefreshTokenServiceTests` |
| No account enumeration | identical login errors + dummy hash timing; identical forgot-password answer | `LoginApiTests`, `PasswordResetApiTests.An_unknown_email_gets_the_same_answer_and_nothing_is_sent` |
| Brute force | lockout 5 × 15 min; code attempts limited; rate limit 20/min/IP on `/auth/*` | `LoginApiTests`, `RegistrationApiTests`, `PasswordResetApiTests.Five_wrong_sms_codes_block_the_code` |
| Refresh token not reachable by JavaScript | HttpOnly + Secure + SameSite=Strict cookie, path `/api/v1/auth`; access token in memory only | `LoginApiTests`, frontend `session.test.ts` |
| Stolen refresh token | rotation + reuse detection revokes every session (and is audited) | `RefreshTokenServiceTests`, `AuditLogApiTests.A_reused_refresh_token_is_recorded_as_a_security_event` |
| Tenant id from the client never trusted | shop resolved server-side; membership re-checked every request | `AuthorizationApiTests.Request_parameters_and_headers_cannot_switch_to_another_shop`, `TenantResolverTests` |
| Permissions checked server-side, per shop | role reloaded from the database; disabled member refused at once | `AuthorizationApiTests` (roles, disabled member), `PermissionAuthorizationTests` |
| Super Admin separated from shop roles | no shop permission without an audited support access; role re-checked each request | `AuthorizationApiTests`, `AdminStoreAccessApiTests` |
| Tenant isolation (US-068) | query filter + save interceptor + database constraints | `TenantIsolationTests` and the Phase 1 isolation suite |
| CORS | only configured origins, credentials allowed | `CorsTests` |
| Vulnerable packages | `dotnet list package --vulnerable`: none (Microsoft.Bcl.Cryptography pinned 10.0.16) | checked 2026-12-17 |

## 4. Remaining issues and decisions needed

Decisions for you:
1. **Email and SMS providers** — which services (e.g. an SMTP/transactional email service and a Tunisian SMS gateway)?
   Until then nothing is sent outside Development (the API answers 503 for sign-up codes).
2. **Staff invitations** (US-010 to US-012: invite, accept, change role, disable) — not in this phase's brief;
   suggested at the start of the dashboard work. Audit actions for membership changes will follow the same model.
3. **First Super Admin in production** — today only the development seed (`Seed:AdminEmail` /
   `Seed:AdminPassword`) creates one. Your `Seed:AdminPassword` secret still holds the placeholder text,
   so no Super Admin exists in `tunishop_dev` yet.

Known limits (planned later):
- Super Admin area: only the list of shops; the "enter this shop" button (support access) has an API but no screen yet.
- Customer (storefront) accounts: same rules, built with the storefront phase.
- Users with several shops: login opens the oldest active membership; a "switch shop" endpoint is described in the code.
- A page reload during sign-up returns to step 1 (the step-3 ticket is kept in memory only, on purpose).
- Housekeeping job to delete expired `PendingRegistrations`, `PasswordResetCodes` and `RefreshTokens` (scheduled-job phase).
- Deployment: forwarded headers behind a proxy (real client IP for rate limiting and audit), HTTPS, production CORS origins.
- Frontend bundle is 530 kB (one file); code splitting when the dashboard grows.
- `E-commerce_app/src/lib/utils.ts` uses double quotes (Prettier warning, file from the shadcn setup); `npm run format` fixes it.
- `src/Web/appsettings.PostgreSQL.json` still contains an old database password in git history: delete the file
  (`git rm`) and change that PostgreSQL password if it is used anywhere else.
- The backend `README.md` is still the template's README; a TuniShop README can replace it (not done: it would overwrite the file).

## 5. Not started
Phase 3 (catalogue & products) — waiting for your approval.
