# Authentication, roles and shop creation (Phase 2)

How merchants sign up, log in and recover their password, how permissions are checked,
and what is written to the audit log. Decisions: CLAUDE.md D11, D17, D18, D19 and §4.2.

## 1. Merchant sign-up (3 steps, D18)

| Step | Endpoint | What happens |
|---|---|---|
| 1. Account | `POST /api/v1/auth/register` `{ email \| phone, password, confirmPassword }` | Password rules checked, password hashed, 6-digit code sent by **email or SMS**. Only a `PendingRegistrations` row is created: **no account yet**. |
| 2. Code | `POST /api/v1/auth/verify` `{ registrationId, code }` | Code checked (10 min, 5 attempts). Returns a single-use **ticket** (30 min). |
| (resend) | `POST /api/v1/auth/resend-code` `{ registrationId }` | New code, previous one invalid. 60 s cooldown, 5 codes max per 24 h. |
| 3. Shop | `POST /api/v1/auth/complete-registration` `{ registrationId, registrationTicket, fullName, storeName, subdomain }` | In **one transaction**: user account, `Store`, Owner `StoreMember`, 14-day trial `Subscription`. Then the user is signed in. |

There is no role choice: whoever signs up is the **Owner** of the new shop.
Codes and tickets are stored as hashes only (HMAC / SHA-256), never in clear text.

## 2. Login, session, logout

- `POST /api/v1/auth/login` `{ identifier, password }`: identifier = email **or** phone.
  Wrong password, unknown account and locked account give the **same** answer (no account enumeration).
  5 failures lock the account for 15 minutes.
- The answer contains a **15-minute access token** (JWT: `sub`, `store_id`, platform roles only) and the
  user/shop description. The **refresh token** (14 days, random 256 bits, stored as a SHA-256 hash) is put in
  an **HttpOnly, Secure, SameSite=Strict cookie** `tunishop_refresh`, limited to `/api/v1/auth`.
- `POST /api/v1/auth/refresh`: new access token; the refresh token is **rotated** every time. Presenting an old
  (already used) refresh token again closes **every** session of the user (possible theft).
- `POST /api/v1/auth/logout`: closes this session (cookie revoked and deleted).
- `GET /api/v1/account/me`, `GET /api/v1/account/memberships`: the signed-in user and their shops.

The shop role is **not** in the token: it is reloaded from the database on every request.

## 3. Password recovery (D17)

| Account | Request | Reset |
|---|---|---|
| Email | `POST /auth/forgot-password { identifier }` → email with a link `{App:FrontendBaseUrl}/reset-password?uid=…&token=…` (1 hour, single use) | `POST /auth/reset-password { userId, token, newPassword, confirmPassword }` |
| Phone only | same request → SMS with a 6-digit code (10 min, 5 attempts, 60 s cooldown) | `POST /auth/reset-password-with-code { phone, code, newPassword, confirmPassword }` |

The answer to `forgot-password` is the same whether the account exists or not. After a reset, every open
session is closed and a locked account is unlocked.

## 4. Roles and permissions (D11, CLAUDE.md §6.1)

- 5 fixed shop roles (`StoreRole`): Owner, Administrator, ProductManager, OrderManager, CustomerService.
  Permissions are code constants (`Permissions`, `RolePermissions`): no database tables.
- Endpoints declare what they need: `.RequirePermission(Permissions.MembersManage)`.
  The check uses the member's role **in the current shop**, loaded from the database by the tenant resolution.
- Platform role `SuperAdmin` (ASP.NET Identity role): `.RequireAuthorization(AuthorizationPolicies.SuperAdmin)`.
  It gives **no** shop permission by itself.

Endpoints so far: `GET /api/v1/store/members` (members.manage), `GET /api/v1/admin/stores` (Super Admin),
`POST /api/v1/admin/stores/{id}/access` (Super Admin).

### Super Admin support access (D19)
`POST /api/v1/admin/stores/{id}/access` returns a 15-minute token for that shop with the **Owner's
permissions** (no refresh token). The SuperAdmin role is checked again in the database on every request,
and opening the access **and every request made with it** are written to the audit log before they run.

## 5. Audit log (brief §11)

`AuditLogs` rows (`AuditActions` constants): `Registration.Started`, `Registration.Verified`,
`Registration.VerificationFailed`, `Account.Created`, `Store.Created`, `StoreMember.Added`,
`Auth.LoginSucceeded`, `Auth.LoginFailed` (with a reason), `Auth.AccountLocked`, `Auth.RefreshTokenReused`,
`Auth.SessionsRevoked`, `Password.ResetRequested`, `Password.ResetCompleted`, `Password.ResetFailed`,
`Admin.StoreAccess.Opened`, `Admin.StoreAccess.Request`.

Never written: passwords, codes, tokens, request bodies. Contacts are masked on failures (`a***@mail.tn`).
Platform events have `StoreId` null (Super Admin only); shop events (e.g. successful logins) carry the shop.

```sql
SELECT "Action", "UserName", "StoreId", "Timestamp" FROM "AuditLogs" ORDER BY "Id" DESC LIMIT 20;
```

## 6. Emails and SMS in development

No provider is connected yet. In **Development** the API writes each message in its console instead of
sending it, marked `[DEV] E-MAIL NOT SENT` / `[DEV] SMS NOT SENT` (that is where the codes and reset links
appear). In any other environment sending fails with 503 until a provider is configured
(the forgot-password answer stays the same, so it reveals nothing).

## 7. Configuration

| Key | Where | Purpose |
|---|---|---|
| `Jwt:SigningKey` | user-secrets / environment | Required, ≥ 32 bytes (see getting-started.md) |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenMinutes`, `Jwt:RefreshTokenDays` | appsettings | Token settings (defaults: tunishop-api, tunishop-app, 15, 14) |
| `App:FrontendBaseUrl` | appsettings.Development.json: `http://localhost:5173` | Base of the password-reset link |
| `RateLimiting:AuthPermitLimit` | appsettings | Requests per minute per IP on `/api/v1/auth/*` (default 20) |
| `Cors:AllowedOrigins` | appsettings.Development.json | Browser origins allowed (credentials enabled) |

## 8. Frontend (E-commerce_app)

Pages: `/register` (+ `/verify`, `/shop`), `/login`, `/forgot-password`, `/reset-password`; protected:
`/dashboard` (merchant), `/admin` (Super Admin). The access token stays in memory only; the session is
restored after a reload with one call to `/auth/refresh`; only one refresh runs at a time, also across tabs
(Web Locks API), because a parallel refresh with the same cookie would be treated as token theft.
See `E-commerce_app/README.md`.

## 9. Tests
`tests/Web.IntegrationTests/Isolation/`: `RegistrationApiTests`, `ShopCreationApiTests`, `LoginApiTests`,
`PasswordResetApiTests`, `AuthorizationApiTests`, `AdminStoreAccessApiTests`, `AuditLogApiTests`,
`RefreshTokenServiceTests`, `TenantResolverTests` (real PostgreSQL test database) and
`tests/Web.IntegrationTests/Auth/` (tokens, permission handler).
