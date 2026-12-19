# Multi-tenancy — how shops are kept apart

Model: **one database, one schema, a `StoreId` column on every shop-owned table** (CLAUDE.md §5).
A bug must never let shop A see or change shop B's data. Protection has four layers.

## 1. The current shop is decided by the server — `TenantResolver`
Runs once per request (`TenantResolutionMiddleware`, after authentication):

| Request | Rule | Result |
|---|---|---|
| Host `fashion.localhost` / `fashion.tunishop.com` | subdomain must be an **active** shop whose current subscription is usable (D25) | shop resolved; unknown → 404, suspended or subscription not usable → 503 |
| Logged-in user with a `store_id` claim | user must be an **active member** or a **non-blocked customer** of that shop (checked in the database) | shop resolved with the member's role, otherwise 403 |
| Super Admin with a support-access token (D19) | SuperAdmin role checked in the database, shop must exist | shop resolved with the Owner's permissions; every request audited |
| Both | must designate the same shop | otherwise 403 |
| Neither | platform request (sign-up, Super Admin...) | no shop |

A shop id sent by the browser (body, query, header) is never used to choose the shop.
Root domains are configured in `Tenancy:RootDomains` (`localhost` in development).
The result is stored in the scoped `ITenantContext`; it cannot change during a request.

## 2. Reading — EF Core query filter "Tenant"
`ApplicationDbContext` adds `StoreId == current shop` to EVERY entity implementing `ITenantOwned`
(automatic for new entities). With no current shop, tenant tables return **nothing** (fail-closed).

Bypassing it — `IgnoreQueryFilters([TenantQueryFilter.Name])` — is allowed only in Super Admin
code and in the tenant resolution itself, always with a comment.
Phase 4 check: no storefront, customer, cart, checkout or delivery handler bypasses it; only `TenantResolver`
does, for its three explicit look-ups made before the shop is known (subscription, membership, customer).

## 3. Writing — `TenantSaveChangesInterceptor` (`TenantRules`)
Before every save, for each tenant-owned row:
- insert: `StoreId` stamped with the current shop; a different `StoreId` → `TenantIsolationException`;
- update / delete: only rows of the current shop; `StoreId` can never change;
- no current shop: no tenant-owned write at all.

## 4. Database constraints (last line of defence)
Per-shop unique indexes, one Owner per shop, composite foreign keys that include `StoreId`
(e.g. an address can only reference a customer of the same shop).

## Special cases (Phase 2 and later)
- **Shop creation:** the handler creates the `Store`, then calls `ITenantContext.SetStore(newStore.Id)`
  before adding the Owner membership and the trial subscription.
- **Super Admin inside a shop** (D19): `POST /api/v1/admin/stores/{id}/access` gives a 15-minute token for
  that shop; the tenant resolution re-checks the SuperAdmin role on every request, gives the Owner's
  permissions and writes each request to the audit log. The same read/write rules then apply.

- **Storefront and customer endpoints** (Phase 4): they answer only on a shop's own address
  (`RequireStorefrontHost()`, 404 elsewhere). A customer token is valid only on its own shop's address and only while
  the customer is not blocked; a token of shop A sent to shop B's address → 403. See `storefront.md` §1.

## Proof (US-068)
- `tests/Web.IntegrationTests/Tenancy/*` — rules without a database (SQL generation, change tracker).
- `tests/Web.IntegrationTests/Isolation/*` — two real shops in PostgreSQL (`tunishop_tests`):
  read / update / delete / insert across shops, StoreId change, no shop, database constraints,
  tenant resolution (members, customers, blocked, disabled, subdomain mismatch).
- `AuthorizationApiTests` — through the real API: roles per shop, `?storeId=` / `X-Store-Id` ignored,
  member disabled after login refused at once. `AdminStoreAccessApiTests` — Super Admin support access.
- Phase 4: `StorefrontApiTests`, `CustomerAuthApiTests`, `CustomerAccountApiTests`, `CartApiTests`, `CheckoutApiTests`,
  `DeliveryMethodsApiTests` — two shops, same customer email in both, cross-shop reads and writes refused.

**Rule for every new feature with shop data:** add at least one isolation test proving that shop A
cannot read or write shop B's rows.
