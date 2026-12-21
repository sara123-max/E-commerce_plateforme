# SaaS management — plans, subscriptions, Super Admin, analytics, audit, monitoring (Phase 6)

Decisions: CLAUDE.md **D36–D51**. This page explains how the Phase 6 backend works; the delivery report is
`phase-6-report.md`, the starting inspection `phase-6-inspection.md`.

## 1. Plan architecture

- `Plans` is a platform table (no `StoreId`): name (2–50, unique, case-insensitive), monthly and yearly price (TND,
  > 0, 3 decimals), `MaxProducts` / `MaxUsers` (1 to 1,000,000, or `null` = unlimited, check constraint
  `CK_Plans_Limits_Positive`), sort order, active flag.
- Plans are **never deleted** (D42). A deactivated plan disappears from `GET /api/v1/plans` and cannot be requested;
  shops already on it keep running until the end of their period.
- Each subscription keeps a **copy** of the plan's name, price for its billing period and limits, taken when the request
  is made (D42). Editing a plan never changes what a shop already asked for or paid.
- Super Admin: `GET/POST /api/v1/admin/plans`, `PUT /{id}`, `PATCH /{id}/status`. Every change is audited with the old
  and new values (`Plan.Created`, `Plan.Updated`, `Plan.Activated`, `Plan.Deactivated`).

## 2. Subscription lifecycle

One shop has several `Subscriptions` rows over time. Which one "runs" is decided by **dates**
(`Subscription.UsableAt(now)`), checked on every request — never by a background task that might be late.

```
              request (Owner)                 confirm payment (Super Admin)
   (trial) ──────────────────► Pending ─────────────────────────────► Active ──► Expired
     │                           │ withdraw (Owner)                       │ cancel (Owner): stays active
     │                           ▼                                        ▼        until its end date
     └─► Expired (trial over)   (row closed)                          Cancelled
```

- `Trial`: created once with the shop (D46), `PlanId` = null, limits = `TrialPolicy` (100 products, 2 users).
- `Pending`: a request (plan + Monthly/Yearly). One per shop (filtered unique index `IX_Subscriptions_StoreId_OnePending`).
  It never interrupts the running period (D41).
- `Active`: paid and confirmed. `StartsAt` / `EndsAt` = one month or one year.
- `Expired` / `Cancelled`: closed by the hourly task (§6) when the end date has passed.
- `Suspended` (enum value) is not used (D45): suspension is a **shop** state (§8).

`GET /api/v1/subscriptions/current` returns `current` (running trial or period), `next` (a confirmed renewal that starts
later), `pending` (waiting for payment), `access` (`Full` / `ReadOnly` / `Suspended`), the usage against the limits
and three flags `canRequest`, `canRenew`, `canCancel` for the buttons.

## 3. Trial

- 14 days, created with the shop at sign-up step 3 (D18), never by an endpoint; one per shop (unique index
  `IX_Subscriptions_StoreId_OneTrial` on `PlanId IS NULL`).
- Reminders 3 days and 1 day before the end (§6).
- When a paid plan is confirmed during the trial, the trial ends at that moment (`EndTrialEarly`).
- After the trial with nothing paid: dashboard **read-only**, storefront closed (D25, D39). No data is deleted.

## 4. Billing logic

- Prices come from the plan copy: `Price` = monthly or yearly price at request time.
- Renewal (same plan as the running paid period): the new period starts when the running one ends — no lost days.
- Plan change (another plan): starts at confirmation; the old period ends then (`EndForPlanChange`). No proration, no
  refund (money is handled offline, D41).
- From a trial or from nothing: starts at confirmation.

## 5. Offline payment

No card, Stripe, PayPal or automatic bank transfer exists in the code. The merchant pays outside the platform (cash,
bank transfer, cheque) and the Super Admin records it:

1. Owner: `POST /api/v1/subscriptions` `{ planId, billingPeriod }` (or `POST /renew`) → a `Pending` row; the Super Admin
   sees it in `GET /api/v1/admin/subscriptions/pending` (oldest first).
2. Super Admin: `POST /api/v1/admin/subscriptions/{id}/confirm-payment` `{ amountPaid?, note? }`
   (`amountPaid` defaults to the copied price; `note` max 500, internal, never shown to the merchant).
3. In ONE transaction, under the shop's subscription lock: the row is checked (still `Pending`, else 409), dates are
   set (§4), the trial or old period is ended, the Owner gets an in-app notice + an email, the action is audited
   (`Subscription.PaymentConfirmed`). Any failure rolls everything back (test `A_failed_confirmation_changes_nothing`).

## 6. Renewal, cancellation, reminders (background task)

- Cancellation (`POST /api/v1/subscriptions/cancel`, D43): only a running **paid** period; it stays active until its
  end date, then becomes `Cancelled`; an email confirms it. Cannot be undone (MVP). A `Pending` request can be
  withdrawn (`DELETE /api/v1/subscriptions/pending`).
- `SubscriptionLifecycleRunner` (Infrastructure) runs every `Subscriptions:CheckIntervalMinutes` (default 60; 0 = off,
  used by the tests). For each shop, under its own tenant and lock, it:
  - sends the reminders (D44): trial 3 days and 1 day before the end; paid period 7 days and 1 day before — not when the
    next period is already paid or a cancellation was requested. In-app + email to the Owner, deduplicated
    (`subscription:{id}:…` keys), so a reminder is never sent twice;
  - closes ended periods (`Expired`, or `Cancelled` after a cancellation).
- Even if the task is stopped, access is still correct: it is computed from the dates on every request.

## 7. Plan limits (D37)

- `PlanLimits` service (Application): `EnsureCanAddProductAsync`, `EnsureCanAddMemberAsync`.
- Products: every product counts. Users: the Owner, `Invited` and `Active` members count; `Disabled` members and the
  Super Admin's support access do not. `null` = unlimited.
- Concurrency-safe: product creation runs in a transaction after `AcquireShopLockAsync(ShopLock.Limits)` (PostgreSQL
  advisory lock per shop), so two simultaneous creations cannot both pass the last free slot.
- Downgrade: nothing is ever deleted. A shop above its new limit keeps everything; only new additions are refused (400,
  French message naming the plan and its limit).
- Staff invitations are not built yet (D38); the future invitation feature must call `EnsureCanAddMemberAsync`.

## 8. Super Admin authorization and shop suspension

- Platform permissions (D50): `platform.stores.read`, `platform.stores.suspend`, `platform.stores.access`,
  `platform.plans.read`, `platform.plans.write`, `platform.subscriptions.read`, `platform.subscriptions.confirm`,
  `platform.audit.read`, `platform.monitoring.read` — all granted to the `SuperAdmin` Identity role.
- `RequirePlatformPermission(...)` → `PlatformPermissionAuthorizationHandler` reads the account's roles **from the
  database** (`IUserAccounts`, cached per request). A forged `role` or `store_id` claim in a token grants nothing. Being
  a shop Owner never makes someone a Super Admin.
- Suspension (D40, `POST /api/v1/admin/stores/{id}/suspend` `{ reason }`, `POST /{id}/activate`):
  - `Stores` keeps `SuspendedAt`, `SuspendedByUserId`, `SuspensionReason` (max 500); both actions are audited;
  - storefront: 503; team: every shop-permission request is refused with **403** and the ProblemDetails extension
    `code = "store_suspended"` and a French explanation; sign-in still works so the message can be shown;
  - the Super Admin's support access (`POST /{id}/access`, D19) still works.
- Read-only after the trial / period (D39): `code = "subscription_inactive"` on any change (non-GET), except the
  subscription endpoints, so the Owner can pay.
- How: `TenantResolver` computes `ShopAccess` (`Full`, `ReadOnly`, `Suspended`) once per request for staff;
  `PermissionAuthorizationHandler` applies it; `ShopAccessAuthorizationResultHandler` writes the 403 with its code.
  Frontend visibility is never used as security.

## 9. KPI calculations (D36, D51)

All from the CURRENT shop's stored data (tenant filter), in the shop's days (its time zone):

| Figure | Rule |
|---|---|
| Revenue (*chiffre d'affaires*) | Totals of orders delivered in the period (delivery + discount included), dated by the delivery; a Returned order is removed |
| Orders | Orders placed in the period, Cancelled excluded |
| Products sold | Units of the lines of orders delivered in the period |
| Customers / new customers | Customer accounts / created in the period |
| Visits | Storefront visitors, one per visitor and shop day (D51) |
| Previous period | Same length, ending the day before `from`; `changes` = % change, `null` when the previous value is 0 |
| Today | Visits, orders and ordered amount of today vs **yesterday up to the same time of day** |
| Visitors right now | Distinct visitors seen in the last 5 minutes |
| Most viewed products | Unique views (one per visitor, product and day) in the period |
| Most popular products | Units sold in delivered orders (order lines' copies: a deleted product keeps its sales) |
| Loyal customers | Delivered orders (count, then total), since the first order; last order = latest non-cancelled |

Audience collection: the storefront calls `POST /api/v1/storefront/visits` `{ visitorId, productId? }` on each page
(anonymous, shop from the host, rate-limited per IP: `RateLimiting:VisitPermitLimit`, default 120/min). One SQL upsert
per call (`VisitRecorder`), so simultaneous page views never lose a count. No IP, account or name is stored; a product
that is not on sale in this shop is ignored. Not built (user's choice, D51): returning-customer rate, carts,
expenses / profit, funnel.

## 10. Monitoring architecture (D47)

`GET /api/v1/admin/monitoring` (`platform.monitoring.read`) returns **real measures only**:

- API process: CPU % measured over 250 ms (all cores = 100 %), working set, managed memory, cores, start time;
- PostgreSQL: `pg_database_size(current_database())`;
- requests since the API started (in-memory `RequestCounter`, filled by `RequestCountingMiddleware` after the tenant
  is resolved; reset by a restart);
- per shop (paged, sorted by requests, search): products, orders, customers, counted members, image storage (size of
  `media/stores/{id}` when the local storage is used, else `null`), requests.
- `notMeasured`: the list of what this installation cannot measure (per-shop CPU/memory, server disk, per-shop database
  size, request history). Nothing is estimated.

System logs (D48): an extra `ILoggerProvider` (`SystemLogLoggerProvider`) — not a second logging system — copies
**Warning and above** into a bounded in-memory queue; `SystemLogWorker` writes them to `SystemLogs` every
`SystemLogs:FlushIntervalSeconds` (5; 0 = off in tests) and deletes lines older than `SystemLogs:RetentionDays` (30).
Each line: time, level, category, message, exception (type, message, first 8 stack lines), shop and `METHOD /path` of
the request (never the query string or body). `SecretScrubber` removes values after password / token / secret / code /
key, verification codes, bearer tokens, JWTs, email local parts and phone numbers before storing. EF Core and the
monitoring code itself are not copied (no loops). Unexpected errors (500) are logged by `ProblemDetailsExceptionHandler`.
`GET /api/v1/admin/logs`: filters `level` (this level and above), `storeId`, `from` / `to`, `search`, pages.

## 11. Audit architecture (D49)

- Explicit lines (`AuditTrail.Add` in the same save, or `WriteNowAsync`): sign-up, login success/failure, **logout**,
  shop creation, support access and every request made with it, plans, subscription request / withdrawal / payment
  confirmation / cancellation / end, shop suspension / reactivation, order creation and status changes.
- Automatic lines (`AuditChangesInterceptor`, same save and transaction as the change): `Data.Updated` (only the changed
  fields, old and new values) and `Data.Deleted` (copy of the deleted record) for stores, members, categories, products,
  variants, images, delivery methods, coupons, customers and addresses. Never stored: any field whose name contains
  password, hash, token, secret, stamp or otp; the technical audit columns; stock quantities and coupon use counts
  (they have their own ledgers: stock movements, orders).
- Append-only: the interceptor refuses any change or deletion of an `AuditLog` row; the database trigger
  `AuditLogs_AppendOnly` (migration `AddAuditLogProtection`) refuses UPDATE / DELETE even from raw SQL.
- Reading: `GET /api/v1/audit-logs` (`audit.read`, Owner / Administrator) = this shop's lines only (explicit
  `StoreId` filter: `AuditLogs` is a platform table without tenant filter); `GET /api/v1/admin/audit-logs`
  (`platform.audit.read`) = everything, `storeId` or `platformOnly=true`. Filters: `action` (exact or a family ending
  with a dot, e.g. `Data.`), `entityType` + `entityId`, `userId`, `from` / `to`, pages.

## 12. Testing

PostgreSQL integration tests (`tunishop_tests`, migrations applied once, tables truncated before each test):
`PlansApiTests`, `SubscriptionsApiTests` (lifecycle, concurrency, rollback, reminders, cancellation),
`AdminStoresApiTests`, `PlanLimitsApiTests`, `DashboardApiTests`, `StoreAnalyticsApiTests`, `AuditTrailApiTests`,
`MonitoringApiTests`, plus `TenantResolverTests`, `AuthorizationApiTests`, `EfModelTests` and the Domain unit tests
(`SubscriptionTests`, `PlanTests`, `StoreTests`, `RolePermissionsTests`).
Test rules learned: background workers are off (`Subscriptions__CheckIntervalMinutes=0`,
`SystemLogs__FlushIntervalSeconds=0`); the test clock only moves **forward**, and every token is issued **before** it
moves (tokens are validated against the real clock; the trial starts "now").

Commands (from `-E-commerce-backend`):
```
dotnet build
dotnet ef database update --project src/Infrastructure --startup-project src/Web
dotnet test
```
