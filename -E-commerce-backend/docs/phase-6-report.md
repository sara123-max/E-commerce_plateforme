# Phase 6 — SaaS management, subscriptions, Super Admin, analytics: final report (backend)

Date: 2026-12-19. Scope: brief "PHASE 6" — **backend only**. Decisions: CLAUDE.md **D36–D51** (D36–D50 approved after
the inspection, D51 decided by you from the analytics mock-up). How everything works: `docs/saas.md`.
Status: **done — backend and frontend approved (2026-12-20).** Phase 7 has not started.

## 1. Implementation summary

| Step | Delivered |
|---|---|
| 1 Inspection | `docs/phase-6-inspection.md`; problems found and fixed: choosing a plan closed the shop, a suspended team could still use the dashboard, the Super Admin policy trusted the token, the product limit was not concurrency-safe, partial audit, no queryable logs |
| 2 Plans | Super Admin CRUD (no delete), activate / deactivate, validation, plan copy in each subscription (D42) |
| 3 Subscriptions | Request, renew, withdraw, cancel; history; state with `canRequest / canRenew / canCancel` (D41, D43) |
| 4 Trial | One per shop (unique index), 14 days, ends early on a paid confirmation (D46) |
| 5 Limits | Products and users (D37), locked per shop, downgrade never deletes |
| 6 Offline payment | Super Admin confirms in one transaction: dates, notice + email, audit (no card / provider code) |
| 7 Super Admin shops | Paged list (search, filters, sort), details, suspend / reactivate with reason (D40), support access |
| 8 Analytics | KPIs with previous period, sales chart, popular products, today vs yesterday, visitors now, most viewed products, loyal customers (D36, D51) |
| 9 Audit | Logout, order creation, automatic old / new values, shop and platform readers, append-only (interceptor + DB trigger) |
| 10 Monitoring / logs | Real process / database / per-shop measures, `notMeasured` list; Warning+ logs stored, scrubbed, 30 days |
| 11 DB validation | 4 migrations reviewed; `EfModelTests` for the new indexes and tables |
| 12 Backend validation | Build + all tests run by you (§10) |

Also fixed on the way: an unexpected error now returns a clean French 500 ProblemDetails (before: no proper response).

## 2. Subscription management

Lifecycle, billing rules, renewal / plan change / cancellation, reminders (3 + 1 days trial, 7 + 1 days paid) and the
hourly task: `saas.md` §2–§6. Access is computed from dates on every request; the task only sends reminders and closes
ended rows. Read-only after expiry (`subscription_inactive`), except the subscription endpoints.

## 3. Limits

`PlanLimits` (Application): products = all products; users = Owner + Invited + Active members (D37). Trial: 100 products,
2 users. Checked inside a transaction after an advisory lock per shop (test: simultaneous creations at the last slot →
one succeeds). Staff invitations are not built (D38) and must call `EnsureCanAddMemberAsync` when they are.

## 4. Super Admin

Platform permissions (`platform.*`, D50) re-read from the database on every request; a forged role or `store_id` claim
gives nothing; an Owner is never a Super Admin. Shop list / details / suspension / support access, plans,
subscriptions and payment confirmation, audit log, monitoring and logs. Suspended shop: storefront 503, team 403
`store_suspended`, sign-in allowed, support access allowed (D40).

## 5. Analytics

KPI rules: `saas.md` §9. All figures come from stored data of the current shop only; each shop sees only its own (tests).
Visits are collected by `POST /api/v1/storefront/visits` (anonymous, shop from the host, rate-limited, one SQL upsert).
Not built on purpose (D51): returning-customer rate, carts, expenses / profit, funnel.

## 6. Audit and monitoring

Audit: `saas.md` §11. Monitoring and system logs: `saas.md` §10. Nothing is estimated; what cannot be measured is listed
in the answer (`notMeasured`).

## 7. API endpoints and authorization

| Endpoint | Access |
|---|---|
| `GET /api/v1/plans`, `GET /api/v1/plans/{id}` | anonymous (active plans) |
| `GET /api/v1/subscriptions/current`, `GET …/history` | `subscription.read` (every role) |
| `POST /api/v1/subscriptions` `{planId, billingPeriod}`, `POST …/renew` `{billingPeriod?}`, `POST …/cancel`, `DELETE …/pending` | `subscription.manage` (Owner) |
| `GET /api/v1/dashboard/kpis`, `…/sales`, `…/top-products`, `…/today`, `…/most-viewed-products`, `…/loyal-customers` | `dashboard.view` (Owner, Administrator) |
| `POST /api/v1/storefront/visits` `{visitorId, productId?}` | anonymous, shop address only, per-IP limit |
| `GET /api/v1/audit-logs` | `audit.read` (Owner, Administrator), this shop only |
| `GET /api/v1/admin/plans`, `POST`, `PUT /{id}`, `PATCH /{id}/status` | `platform.plans.read` / `platform.plans.write` |
| `GET /api/v1/admin/stores`, `GET /{storeId}` | `platform.stores.read` |
| `POST /api/v1/admin/stores/{storeId}/suspend` `{reason}`, `POST …/activate` | `platform.stores.suspend` |
| `POST /api/v1/admin/stores/{storeId}/access` | `platform.stores.access` (audited, D19) |
| `GET /api/v1/admin/subscriptions`, `GET …/pending`, `GET …/{id}` | `platform.subscriptions.read` |
| `POST /api/v1/admin/subscriptions/{id}/confirm-payment` `{amountPaid?, note?}` | `platform.subscriptions.confirm` |
| `GET /api/v1/admin/audit-logs` | `platform.audit.read` |
| `GET /api/v1/admin/monitoring`, `GET /api/v1/admin/logs` | `platform.monitoring.read` |

Errors: ProblemDetails, French messages. 400 validation / business rule, 401 not signed in, 403 permission (with
`code` = `store_suspended` or `subscription_inactive` when that is the reason), 404, 409 (state changed meanwhile, e.g. a
payment already confirmed or a second pending request), 429 (visit limit), 500 (generic message only).

## 8. Database changes

Migrations 13–16 (`docs/database.md`): `AddSaasManagement` (plan copy, request / cancellation / reminder columns,
suspension columns, 2 filtered unique indexes, check constraint, hand-written backfill of the plan copy),
`AddSystemLogsAndAuditProtection` (table `SystemLogs` only), `AddStoreAnalytics` (`StoreVisits`, `ProductViews`),
`AddAuditLogProtection` (hand-written trigger). No table or row deleted, no destructive change. Why two "audit
protection" names: the trigger was first added to migration 14 after you had already applied it, so it never ran; I
put migration 14 back exactly as generated and moved the trigger to the new migration 16.

## 9. Files

**Domain** — created: `Constants/PlatformPermissions.cs`, `Entities/SystemLog.cs`, `StoreVisit.cs`, `ProductView.cs`.
Modified: `Plan.cs`, `Subscription.cs` (rewritten), `Store.cs` (suspension), `Permissions.cs` (`subscription.read`),
`AuditActions.cs`, `NotificationType.cs`.

**Application** — created: `Common/Tenancy/ShopAccess.cs`, `Common/Interfaces/IPlatformMetrics.cs`, `IVisitRecorder.cs`;
`Features/Subscriptions/` (`SubscriptionDtos`, `SubscriptionRules` + `PlanLimits`, `SubscriptionNotifier`,
`MerchantSubscriptions`, `SubscriptionLifecycle`); `Features/Plans/Plans.cs`; `Features/Admin/AdminStoreDetails.cs`,
`AdminSubscriptions.cs`; `Features/Dashboard/MerchantDashboard.cs`, `StoreAnalytics.cs`; `Features/Audit/AuditLogs.cs`;
`Features/Monitoring/PlatformMonitoring.cs`. Modified: `Features/Admin/GetAllStores.cs` (rewritten), `ICurrentMembership`,
`IApplicationDbContext` (lock, new sets), `IRefreshTokenService` (returns the closed session), `AuditTrail` (old values),
`SaveProduct.cs` (limit + lock), `Auth/Login/RefreshSession.cs` (logout audit), `Orders/Checkout.cs` (order audit),
`DependencyInjection.cs`.

**Infrastructure** — created: `Subscriptions/SubscriptionLifecycleRunner.cs`, `Data/Interceptors/AuditChangesInterceptor.cs`,
`Monitoring/PlatformMetrics.cs`, `Monitoring/SystemLogs.cs`, `Analytics/VisitRecorder.cs`, configurations `SystemLog`,
`StoreVisit` + `ProductView`, migrations 13–16. Modified: `TenantResolver`, `CurrentMembership`, `ApplicationDbContext`,
`RefreshTokenService`, configurations `Store`, `Subscription`, `Plan`, `DependencyInjection.cs`.

**Web** — created: endpoints `Plans`, `Subscriptions`, `AdminPlans`, `AdminStores`, `AdminSubscriptions`, `Dashboard`,
`AuditLogs` (+ `AdminAuditLogs`), `AdminMonitoring` (+ `AdminSystemLogs`); `Infrastructure/RequestCountingMiddleware.cs`.
Modified: `Authorization/PermissionAuthorization.cs` (rewritten), `ProblemDetailsExceptionHandler.cs` (500 fallback),
`TenantResolutionMiddleware`, `RateLimitingPolicies` (`visits`), `Storefront.cs` (visits), `DependencyInjection.cs`,
`Program.cs`, `appsettings.json` (`Subscriptions`, `SystemLogs`).

**Tests** — Domain: `SubscriptionTests` (rewritten), `PlanTests`, `StoreTests`, `RolePermissionsTests`. Integration:
`SaasApiTestBase`, `PlansApiTests`, `SubscriptionsApiTests`, `AdminStoresApiTests`, `PlanLimitsApiTests`,
`DashboardApiTests`, `StoreAnalyticsApiTests`, `AuditTrailApiTests`, `MonitoringApiTests`; updated `TenantResolverTests`,
`StorefrontApiTests`, `AuthorizationApiTests`, `EfModelTests`, both test factories.

**Docs** — `phase-6-inspection.md`, `saas.md`, `phase-6-report.md`, `database.md`; root `CLAUDE.md` (D36–D51).

## 10. Build and test results (only what was actually run, on your machine)

- Run after steps 2–7: build OK; 677 tests, 675 passed, 2 failed (a test reading a response twice; unexpected errors had
  no proper 500) → fixed.
- Run after steps 8–10 + D51: build OK; 707 tests, 704 passed, 3 failed (two test mistakes about sign-up data and the
  test clock; the audit trigger not applied, see §8) → fixed.
- Final run: you reported **build, database update and tests succeeded**. I did not see that run's summary lines.

## 11. Remaining issues

Blocking: none known.

Optional / later:
- Staff invitations (US-010–012, D38) — the user limit is ready for them.
- Real email / SMS providers (D32): reminders and confirmations are queued and printed in the console until then.
- Monitoring: CPU and memory are for the whole API, not per shop; request counters reset on restart; no server-disk or
  external metrics (Prometheus, Application Insights…) integration.
- System logs: a Warning that happens while the queue is full (10,000 lines) is dropped (the API never waits for its logs).
- Visits: no retention purge yet for `StoreVisits` / `ProductViews`; staff previewing the storefront are counted; bots
  are only limited by the per-IP rate. A privacy-notice line about the visitor id is a legal point to check per shop.
- Tests: `PostgresTestBase` uses a fixed date (2026-12-17) for its seeded trials. Checked on 2026-12-21: only
  `TenantIsolationTests` (no clock) and `TenantResolverTests` (its own test clock starting at that date) use it, so
  nothing depends on the real date and no change is needed after 2026-12-31.
- Your local Super Admin seed password does not meet the password rules (startup warning) — change it in your user-secrets
  (8+ characters, an uppercase letter, a lowercase letter and a digit); the account is created at the next start.

## 12. Commands

From `-E-commerce-backend`:
```
dotnet build
dotnet ef database update --project src/Infrastructure --startup-project src/Web
dotnet test
dotnet run --project src/Web
```
Settings: `Subscriptions:CheckIntervalMinutes` (60), `SystemLogs:FlushIntervalSeconds` (5), `SystemLogs:RetentionDays`
(30), `RateLimiting:VisitPermitLimit` (120 per minute).

## 13. Frontend preparation (contracts, written before the frontend)

Merchant dashboard (French UI):
- **Abonnement** page: `GET /subscriptions/current` → `{ current, next, pending, access, usage, canRequest, canRenew,
  canCancel }`; plans from `GET /plans` (`{ id, name, monthlyPrice, yearlyPrice, maxProducts, maxUsers }`, null =
  illimité); actions request / renew / cancel / withdraw. Show the offline-payment instructions after a request.
- **Global banner**: on any 403 with `code` `subscription_inactive` (read-only, link to Abonnement) or `store_suspended`
  (French `detail` from the API); disable write buttons when `access` ≠ `Full` (comfort only — the API enforces it).
- **Tableau de bord** (from your mock-up): header cards from `GET /dashboard/today` (`visitorsNow`, `visits` /
  `visitsYesterday`, `orders` / `ordersYesterday`, `orderedAmount` / `orderedAmountYesterday`); period pills → `from` /
  `to` on `GET /dashboard/kpis` (`previous`, `changes` — null = "—"); chart `GET /dashboard/sales?granularity=Day|Month`;
  `GET /dashboard/most-viewed-products?limit=5`; `GET /dashboard/loyal-customers?limit=5`; `GET /dashboard/top-products`.
  Amounts in TND with 3 decimals; French labels; sections from the mock-up that we decided not to build are left out.
- **Storefront**: create a random `visitorId` once (kept in `localStorage`) and call `POST /storefront/visits` on each
  page change (with `productId` on a product page); ignore errors (never block the page).
- **Journal d'audit** (Owner / Administrator): `GET /audit-logs` with filters and pages.

Super Admin area (separate layout, visible only to the SuperAdmin role — the API checks it anyway): shops list / detail
(suspend with reason, reactivate, open support access), plans (create / edit / activate), pending payments
(confirm with amount and note), all subscriptions, audit log, monitoring (with the `notMeasured` list shown), system logs.

## 14. Frontend delivered (after approval)

Built step by step, each step checked by you (lint, type check, Vitest and build passed on my side before each delivery;
240 frontend tests at the end):

| Step | Screens |
|---|---|
| 1 | **Abonnement** (`/dashboard/subscription`): current plan card, usage of the limits, pending request with the offline-payment instructions, plan cards (Lavender / Jordy Blue / YInMn Blue), history; **access banner** (suspended, read-only, trial ending) |
| 2 | **Tableau de bord** (`/dashboard`, from your mock-up): "Aujourd'hui en direct" header (soft light grey, trend curves), period bar with comparison, KPI cards, most viewed products, loyal customers, sales chart (plain SVG, no chart library), best sellers |
| 3 | Storefront **page views** (anonymous visitor id in local storage, errors ignored); **Journal d'audit** (`/dashboard/audit`) with old / new values |
| 4 | **Super Admin area** (`/admin`): shops (detail, suspend with reason, reactivate, support access with "Quitter l'accès support"), pending payments (confirm with amount and note), subscriptions, plans (create, edit, offer / withdraw), audit log, monitoring (with "Non mesuré"), system logs |

Closing changes: request log lines now write the account id only, never its e-mail or phone (`LoggingBehaviour`,
`PerformanceBehaviour`). `src/features/admin/pages/AdminHomePage.tsx` (temporary Phase 2 page) was unused and
has been deleted (2026-12-21).
