# Phase 6 — Step 1: inspection report (backend)

Date: 2026-12-19. Read: `CLAUDE.md` (D1–D35), backend source (Domain, Application, Infrastructure, Web), the 12
migrations, the backlog v2 (US-052…067, US-078, US-010…012) and the specification (modules 15–18).
No code was changed for this step. The development database state was not queried from here: the migration list on
disk ends with `20261219041219_AddCoupons`, which you applied ("succeeded").

## 1. What already exists

| Area | Existing | Where |
|---|---|---|
| Plans | `Plan` (name, monthly / yearly price, `MaxProducts` / `MaxUsers` with **null = unlimited**, `IsActive`, `SortOrder`); 3 plans seeded only when the table is empty (110/1 100, 300/3 000, 400/4 000 DT; 100/2, 1 000/10, unlimited) | `Domain/Entities/Plan.cs`, `ApplicationDbContextInitialiser` |
| Subscription | `Subscription` (tenant-owned): plan, billing period, status Trial / Pending / Active / Expired / Cancelled / Suspended, trial end, start / end, amount paid, confirmed by / at, payment note; methods `StartTrial`, `ChoosePlan`, `ConfirmPayment`, `Expire`, `Suspend`, `Cancel`, `IsUsable` | `Domain/Entities/Subscription.cs` |
| Trial | Created once, in the same transaction as the shop (registration step 3, D18), 14 days; limits in `TrialPolicy` (100 products, 2 users) | `CompleteRegistration.cs`, `TrialPolicy.cs` |
| Product limit | Checked when a product is created: Active → plan limit, otherwise the trial limit (D20) | `ProductRules.EnsureProductLimitAsync` |
| Storefront availability | Shop `Active` **and** current subscription usable, else 503 "Boutique indisponible" (D25) | `TenantResolver` |
| Super Admin | Identity role `SuperAdmin`; policy `SuperAdmin`; `GET /api/v1/admin/stores` (simple list); support access to a shop (D19, audited, role re-read in DB) | `AdminStores.cs`, `OpenStoreAccess.cs` |
| Shop permissions | Code constants + `RolePermissions` (D11), incl. `dashboard.view`, `subscription.manage` (Owner), `audit.read`, `members.manage` | `Domain/Constants` |
| Audit | `AuditLog` (store nullable, user, action, entity type / id, old / new JSON, IP, time); `AuditTrail` service; events: registration, login success / failure, lockout, password reset, refresh-token reuse, sessions revoked, store created, support access, order status changed, customer renamed / blocked / unblocked | `AuditTrail.cs`, `AuditActions.cs` |
| Order history | `OrderStatusHistory` (initial Pending entry at checkout + every change, author, note) | `Order.cs` |
| Notifications | Outbox (in-app, email, SMS), background sender (D32) | Phase 5 |
| Logging / telemetry | `ILogger` to the console; OpenTelemetry logs / traces / metrics exported **only** when `OTEL_EXPORTER_OTLP_ENDPOINT` is set (not set in development) | `ServiceDefaults/Extensions.cs` |

## 2. Problems found in earlier phases that affect Phase 6

1. **Choosing a plan during the trial would close the shop.** `ChoosePlan` turns the current (trial) row into
   `Pending`; the storefront takes the most recent row and `IsUsable(Pending)` is false → 503 until the Super Admin
   confirms. Same risk for a renewal requested during a paid period. A request must be a separate row that does not
   replace the running period.
2. **A suspended shop's team can still use the dashboard.** The resolver checks the shop status only for
   storefront hosts (subdomain), not for a staff token. US-060 requires the team to be blocked too.
3. **There is no way to add a staff member.** Staff invitations (US-010–012) were moved out of Phase 2 and never
   built; the only membership ever created is the Owner at sign-up. The user limit has nothing to guard yet.
4. **The `SuperAdmin` policy trusts the role inside the token.** The token is signed, so it cannot be forged, but a
   removed role stays valid until the token expires (≤ 15 min). Shop permissions and the support access already
   re-read the database; platform endpoints should too.
5. **The product limit is not safe against two simultaneous creations** (count then insert, no lock), and it uses
   the plan limit while the status is `Active` even if the paid period has ended.
6. **Audit is partial:** logout is not recorded; order creation is not recorded (only its history row); there is no
   general record of data changes or deletions (old values are never filled); no endpoint reads the audit log; audit
   rows are protected only by the code (private setters), not by the database.
7. **No queryable logs and no metrics store:** logs go to the console only, so US-063 (filter by shop, date, level)
   and US-062 (CPU, storage, requests per shop) cannot work without something new.
8. `Subscription.Suspended` exists (D2) while shop suspension is `Store.Status`: two places for one idea.

## 3. Decisions to approve before coding

See the chat message of 2026-12-19 (numbered 1–14). Once approved they will be recorded in `CLAUDE.md` (D36+).

## 4. Planned database change (one migration, after approval)

- `Subscriptions`: request data (requested at / by), copy of price and limits at request time, cancellation
  (requested at / by, effective date), reminder flags; filtered unique indexes: one `Pending` request per shop,
  one trial per shop.
- `Stores`: suspended at / by / reason.
- Audit rows made read-only in PostgreSQL (trigger refusing UPDATE / DELETE) — if approved.
- `SystemLogs` table (US-063) and request counters (US-062) — only if approved.
- Existing rows: kept; the new copies of price / limits are filled from their plan by the migration.
