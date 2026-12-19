# Phase 4 — Storefront, cart, checkout, Espace Client: final report

Date: 2026-12-18. Scope: brief "PHASE 4" (storefront, customer accounts, cart, cash-on-delivery checkout, Espace Client).
How everything works: `docs/storefront.md`. Decisions: CLAUDE.md **D22–D28** (all approved during the phase).
Status: **delivered, waiting for your approval.** Phase 5 has not been started.

## 1. Features implemented

| Area | Backend | Frontend |
|---|---|---|
| Shop by address (US-040) | Shop resolved from the host subdomain; unknown → 404, shop not active or subscription not usable → 503 (D25); storefront endpoints only on a shop's address | One app: storefront on `<shop>.localhost:5173`, platform on `localhost:5173` |
| Public catalogue (US-041/042) | Shop info, categories with counts, products (search, category with sub-categories, price range, on sale, in stock, sort, pages), product page with available units | Automatic home (D23), catalogue with filters in the URL, product page (photos, options, quantity), 404 page |
| Customer accounts (US-074/075) | Sign-up in 2 steps with a 6-digit code (email or SMS), login, refresh, logout, password reset by code (D27); account per shop (D13) | `/register`, `/login`, `/forgot-password`; session in memory + HttpOnly cookie |
| Cart (US-025–027, D26) | Server cart for customers (add, change, remove, merge the browser cart with notices); price and availability always from the catalogue | Browser cart for visitors (ids and quantities only), merged at login; redesigned `/cart` page |
| Checkout (US-028–030, 043–045) | Cash on delivery only (D8); address and delivery method checked; idempotent; per-shop lock; prices, fee and number computed on the server; cart emptied | `/checkout` (address, delivery method for that governorate, COD, message) → `/order-confirmed/:number` |
| Stock (D22) | Available = stock − units in Pending orders; checked again in the locked checkout | Availability shown everywhere; lines with a problem block the checkout |
| Delivery methods (US-073, D23, D28) | CRUD with permission `delivery.manage`: type, carrier, fee, free threshold, governorates, min/max days, shown/hidden | `/dashboard/delivery` list + 6-section form page; warning when no method is offered |
| Espace Client (US-046, 076/077) | Profile (name), addresses (≤ 10, one default), my orders (paged), one order with status history | `/account/orders`, `/account/orders/:number` (tracking), `/account/addresses`, `/account/profile`, logout |

Not done, as required by the brief: merchant order management and statuses, merchant customer management, Super
Admin order monitoring, subscription management, analytics, online payments (none exists), coupons (D24 → Phase 5).

## 2. Files created and modified

Backend (`-E-commerce-backend`) — **created**:
- Domain: `Entities/CustomerRegistration.cs`, `DeliveryMethod.cs`, `Cart.cs`, `CartItem.cs`, `Order.cs`, `OrderItem.cs`,
  `OrderStatusHistory.cs`, `Payment.cs`; `Enums/DeliveryType.cs`; `Constants/TunisianGovernorates.cs`
- Application: `Features/Storefront/` (`StorefrontCatalogue`, `StorefrontDtos`); `Features/CustomerAccount/`
  (`CustomerAccountDtos`, `CustomerServices`, `CustomerSignUp`, `CustomerLogin`, `CustomerPasswordReset`, `CustomerAddresses`);
  `Features/Delivery/DeliveryMethods.cs`; `Features/ShoppingCart/Cart.cs`; `Features/Orders/` (`PendingQuantities`, `Checkout`, `CustomerOrders`)
- Infrastructure: `Data/Configurations/Tenant/` (`CustomerRegistration`, `DeliveryMethod`, `Cart`, `CartItem`, `Order`, `OrderItem`,
  `OrderStatusHistory`, `Payment` configurations); 4 migrations (§4)
- Web: `Endpoints/Storefront.cs`, `StorefrontAuth.cs`, `StorefrontAccount.cs`, `StorefrontCart.cs`, `StorefrontCheckout.cs`,
  `DeliveryMethods.cs`; `Infrastructure/StorefrontHostFilter.cs`, `CustomerRefreshTokenCookie.cs`
- Tests: `Domain.UnitTests/Entities/CustomerRegistrationTests.cs`, `DeliveryMethodTests.cs`;
  `Web.IntegrationTests/Isolation/` `StorefrontApiTestBase`, `StorefrontApiTests`, `CustomerAuthApiTests`, `CustomerAccountApiTests`,
  `CartApiTests`, `CheckoutApiTests`, `DeliveryMethodsApiTests`
- Docs: `docs/storefront.md`, `docs/phase-4-report.md`

Backend — **modified**: `Domain/Entities/Subscription.cs` (`IsUsable`, D25); `Application/DependencyInjection.cs`;
`IApplicationDbContext.cs` + `ApplicationDbContext.cs` (new tables, `AcquireCheckoutLockAsync`); `IUserAccounts.cs` +
`Infrastructure/Identity/UserAccounts.cs` (customer accounts); `Infrastructure/Tenancy/TenantResolver.cs` and
`Web/Infrastructure/TenantResolutionMiddleware.cs` (D25, 503); tests `TenantResolverTests`, `SubscriptionTests`,
`EfModelTests`, `Auth/PostgresApiFactory`; docs `database.md`, `multi-tenancy.md`, `getting-started.md`; `CLAUDE.md` (D22–D28).

Frontend (`E-commerce_app`) — **created**:
- `src/features/storefront/` — `router.tsx`, `shop.ts`; `api/` (client, types, catalogue-api); `layout/` (StorefrontLayout,
  shop-context); `pages/` (ShopHomePage, CataloguePage, catalogue-filters, ProductPage, ShopPageNotFound); `components/`
  (Price, ProductImage, ProductCard, QuantityStepper); `customer/` (customer-api, customer-session, guards, CustomerAuthCard,
  CustomerLoginPage, CustomerRegisterPage, CustomerForgotPasswordPage, AccountPage, AddressForm, addresses-api);
  `cart/` (local-cart, cart-api, use-cart, use-cart-view, CartPage); `checkout/` (CheckoutPage, OrderConfirmedPage,
  delivery-rules); `orders/` (orders-api, OrderStatusBadge); `account/` (OrdersPage, OrderDetailPage, AddressesPage,
  ProfilePage); tests `storefront.test.tsx`, `local-cart.test.ts`, `customer.test.tsx`, `checkout.test.tsx`, `account.test.tsx`
- `src/features/delivery/` — `delivery-api.ts`, `delivery-form.ts`, `ZonePicker.tsx`, `DeliveryMethodsPage.tsx`,
  `DeliveryMethodFormPage.tsx`, `delivery.test.tsx`
- `src/lib/shop-host.ts`, `governorates.ts` (+ tests)

Frontend — **modified**: `src/App.tsx` (storefront or platform by address), `src/app/providers.tsx`, `src/app/router.tsx`
(delivery pages), `src/lib/api-client.ts` (`createApiClient` for the storefront API), `src/lib/env.ts`, `src/env.d.ts`,
`.env.example`, `src/lib/permissions.ts` (`delivery.manage`), `src/layouts/dashboard-nav.ts` (Livraison), `README.md`.
**Removed** by you: `src/features/delivery/DeliveryMethodFormDialog.tsx` (replaced by the form page).

## 3. API endpoints added

32 endpoints, full tables in `docs/storefront.md` §2–§8:

| Group | Endpoints | Access |
|---|---|---|
| `/api/v1/storefront` | `GET /`, `/categories`, `/products`, `/products/{id}`, `/governorates`, `/delivery-methods` | public, shop address only |
| `/api/v1/storefront/auth` | `POST register, verify, resend-code, login, refresh, logout, forgot-password, reset-password` | public, rate-limited, shop address only |
| `/api/v1/storefront/cart` | `GET`, `POST items`, `PUT items/{id}`, `DELETE items/{id}`, `POST merge` | customer of the shop |
| `/api/v1/storefront/checkout` | `POST` | customer of the shop |
| `/api/v1/storefront/account` | `GET/PUT me`, `GET/POST addresses`, `PUT/DELETE addresses/{id}`, `GET orders`, `GET orders/{number}` | customer of the shop |
| `/api/v1/delivery-methods` | `GET`, `POST`, `PUT {id}`, `DELETE {id}` | merchant, `delivery.manage` |

## 4. Database changes and migrations

| Migration | Change |
|---|---|
| `20261218013940_AddCustomerRegistrations` | new table `CustomerRegistrations` |
| `20261218021611_AddCartAndDeliveryMethods` | new tables `DeliveryMethods`, `Carts`, `CartItems` |
| `20261218023528_AddOrders` | new tables `Orders`, `OrderItems`, `OrderStatusHistory`, `Payments` |
| `20261218191528_AddDeliveryMethodDetails` | `DeliveryMethods`: + `Type`, `Carrier`, `FreeShippingThreshold`, `Governorates` (`text[]`), `MinDays`, `MaxDays`, 2 checks; − `EstimatedDelay`; a data step gives existing methods valid values (all 24 governorates, home delivery, own service) |

Each was generated by you with `dotnet ef migrations add`, read before applying, and only adds what is listed (no other
table touched, nothing dropped except the old delay text, as you chose). All tables are tenant-owned; parents and children
are linked with composite keys `(XId, StoreId)` (order lines keep a simple, nullable link to the product). Applied to `tunishop_dev` at API start and to `tunishop_tests` by the tests. Step 4.1 needed no migration.

## 5. How shop subdomains work

`fashion.localhost:5173` (later `fashion.tunishop.com`) is shop `fashion`. The frontend picks the storefront app from
the address and calls the API on the same shop address (`fashion.localhost:5000`). The API reads the shop **only from
the host**: unknown → 404, unavailable → 503 (D25), a token of another shop → 403, a storefront endpoint on the
platform address → 404. No body, query string, header or frontend state can choose the shop. Details: `docs/storefront.md` §1,
`docs/multi-tenancy.md`.

## 6. Customer authentication

Accounts per shop (D13). Sign-up: name + email **or** phone + password → 6-digit code (10 min, 5 attempts, 60 s between
codes, 5 codes) → account created and signed in. Login with email or phone; lockout after repeated failures. Access token
15 min in memory; refresh token rotated, in the HttpOnly cookie `tunishop_customer_refresh` (path
`/api/v1/storefront/auth`, on the shop's address), reuse detected. Forgotten password: code by email or SMS (D27), no
account enumeration, all sessions closed after a reset. Only hashes are stored; passwords, codes and tokens are never logged.

## 7. Cart and checkout behaviour

- Visitor cart in the browser (product, variant, quantity only — no price), merged into the server cart at login with a
  notice for each change (D26). Limits: 99 units per line, 50 lines.
- Every display reads today's price and availability; a line with a problem blocks the checkout.
- An account is required to order (D26). Checkout: own address, active method that **serves the address's governorate**,
  optional message (500 characters). Inside one transaction with a per-shop lock: cart checked again, prices copied
  from the catalogue, fee computed (free from the method's threshold), number `#1001`, `#1002`… per shop, cart emptied.
- The same `idempotencyKey` (one per checkout page) always returns the same order: a double click gives one order.
- The order keeps a copy of everything (customer, address, method, delay, prices).

## 8. Cash on delivery

The only payment method. Each order gets a `Payment` row `CashOnDelivery` / `Pending` with the order total; the customer
sees "À payer à la livraison". No card data, no payment provider, no online payment code exists. Marking a payment as
paid comes with the merchant's order management (Phase 5).

## 9. Stock handling (D22)

The stock is decreased when the merchant **confirms** an order (Phase 5), not when it is placed. Meanwhile, units in
**Pending** orders are kept aside: available = stock − pending units, computed on the fly (no reservation table), per
product and variant, used by the storefront, the cart and the checkout, and checked again inside the locked checkout
transaction, so the last unit cannot be sold twice.

## 10. Tests executed and their actual results

| Suite | Result | Run by |
|---|---|---|
| Frontend (Vitest): **24 files, 161 tests** (101 before Phase 4) | **161 passed**; TypeScript (`tsc -b`), ESLint and production build OK | Claude, on a copy of the frontend, 2026-12-18 |
| Backend (NUnit, PostgreSQL `tunishop_tests`) | **Passed** at every step. Two failing runs were fixed during the phase: 159 failures from a duplicate endpoint name (`Register`), then 1 failure from a response read twice. After the D28 change (19 new tests) you reported "succeeded"; the final total was not pasted (about **481** expected) | you, 2026-12-18 |
| Manual, in the browser | Storefront, sign-up, cart, checkout and delivery methods tried by you ("succeeded", 3 delivery methods created) | you, 2026-12-18 |

Final run to record here (paste the summary lines):
```powershell
# -E-commerce-backend (stop the API first)
dotnet test CleanArchitecture.slnx
# E-commerce_app
npm test; npm run lint
```

Cross-shop tests exist for every area: catalogue, customer accounts (same email in two shops, token of shop A on
shop B), addresses, cart, checkout (another shop's method or address refused, numbering per shop), orders (another
customer's order 404) and delivery methods.

## 11. Known issues and limits

- **Merchants cannot see orders yet** (Phase 5, as required): orders stay "En attente de confirmation".
- **Pending orders hold stock with no time limit** (D22) until the merchant confirms or cancels them in Phase 5.
- **Pickup and relay-point types are labels**: every type still asks for an address (D28).
- **Free delivery threshold uses the subtotal**; with coupons (Phase 5) we must decide subtotal before or after discount.
- **No order e-mail / SMS** to the customer or the merchant yet (notifications are Phase 5).
- Customers **cannot change their login email/phone or their password from the account** (password: "Mot de passe
  oublié ?" works). Proposed for after Phase 4.
- Homepage is automatic (D23); homepage editor (US-072), brands and reviews come later.
- The governorate list exists in the backend and in the frontend (`src/lib/governorates.ts`); the server is the authority.
- Default React Router error screen ("Unexpected Application Error") — a friendlier page is listed in CLAUDE.md.
- Old reminders: remove `src/Web/appsettings.PostgreSQL.json` from git (old password inside); `Seed:AdminPassword` still
  holds the placeholder; commit both repositories.

## 12. Decisions that need your approval

1. **Cart limits**: 99 units per line, 50 different lines. OK?
2. **Pending orders without expiry** until Phase 5 (alternative: cancel automatically after N days). OK for now?
3. **Free delivery threshold** on the subtotal; with coupons, compare **after** the discount (proposal for Phase 5)?
4. **Approve Phase 4** so that Phase 5 (orders, customers, notifications, invoices, coupons) can start.

D22–D28 were approved during the phase and are recorded in CLAUDE.md.

## 13. Commands to start and test the application

```powershell
# 1 — Backend, in -E-commerce-backend
dotnet build CleanArchitecture.slnx
dotnet test CleanArchitecture.slnx
dotnet run --project src/Web            # API: http://localhost:5000, docs: http://localhost:5000/scalar
#    (pending migrations are applied at start in Development; or explicitly:)
dotnet ef database update --project src/Infrastructure --startup-project src/Web

# 2 — Frontend, in E-commerce_app (second window)
npm install          # first time only
npm test
npm run lint
npm run dev          # platform: http://localhost:5173 — shops: http://<shop>.localhost:5173
```

## 14. Step-by-step: two shops on your computer

1. Start the API and the frontend (§13).
2. **http://localhost:5173/register** → create shop **fashion** (the code is in the API console, `[DEV] E-MAIL NOT SENT`).
   Log out; create shop **deco** with another email.
3. In each dashboard: **Catégories** (one category), **Produits** (2–3 products with stock and a photo),
   **Livraison → Nouveau mode** (fee, zone including your governorate, delay).
4. Open **http://fashion.localhost:5173** and **http://deco.localhost:5173**: each shows its own name, products and delivery.
5. On fashion: **Créer un compte** (code in the API console) → add products → **Panier** → **Commander** → add an address →
   choose the delivery → **Confirmer la commande** → order **#1001**, then **Mon compte → Mes commandes**.
6. On deco: the same email is unknown — create another account there; its first order is also **#1001**.
7. Isolation: signed in on fashion ≠ signed in on deco; deco's account never shows fashion's orders;
   **http://nothing.localhost:5173** → "Boutique introuvable".
8. Stock (D22): set a product's stock to 1, order it with one customer; with another customer it is now out of stock.
9. Zones (D28): give a method only "Sfax"; with an address in Tunis it is not offered at checkout.
