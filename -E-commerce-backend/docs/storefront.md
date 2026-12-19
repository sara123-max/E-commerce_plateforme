# Storefront, customers, cart, checkout (Phase 4)

How the customer side of TuniShop works: the public shop, customer accounts, the cart, the cash-on-delivery
checkout, delivery methods and the Espace Client. Decisions: CLAUDE.md **D22–D28**. Report: `phase-4-report.md`.

## 1. One shop = one address

Each shop has its own address: `<subdomain>.<root domain>` — `fashion.localhost:5173` in development,
`fashion.tunishop.com` later. The platform itself (sign-up, merchant dashboard, Super Admin) stays on the root
domain (`localhost:5173`).

**Frontend.** One React app serves both. `App.tsx` reads `window.location.hostname` (`shopSubdomainOf`,
`src/lib/shop-host.ts`): a shop name → the storefront router (`features/storefront/router.tsx`); otherwise → the
platform router. Reserved names (`www`, `api`, `admin`…) are never shops. The storefront calls the API **on the
shop's own address** too: `http://fashion.localhost:5000/api/v1` (setting `VITE_STOREFRONT_API_URL`, default = the
shop name in front of the `VITE_API_BASE_URL` host; root domains in `VITE_ROOT_DOMAINS`, default `localhost`).

**Backend.** The shop always comes from the request **host**, never from the browser:
1. `TenantResolutionMiddleware` → `TenantResolver` reads the subdomain (`Tenancy:RootDomains`).
   Unknown shop → **404**. Shop not `Active`, or its current subscription not usable (trial over, paid period
   ended — D25) → **503** "boutique indisponible".
2. If the request carries a token, its `store_id` must be the same shop, and the account must be an active member
   or a **non-blocked customer of that shop** — otherwise **403**. A customer of `fashion` cannot use their token on
   `deco`.
3. Every storefront / customer endpoint group has `RequireStorefrontHost()` (`StorefrontHostFilter`): called on the
   platform address it answers 404.
4. All queries then go through the tenant query filter; no Phase 4 handler uses `IgnoreQueryFilters()` (only the
   resolver does, for its three explicit look-ups before the shop is known). No request body, query string or
   header can choose the shop.

## 2. Public storefront API (no account needed)

| Method | Path (`/api/v1/storefront…`) | What |
|---|---|---|
| GET | ` ` | Shop identity: name, description, logo, contact, currency |
| GET | `/categories` | Flat list with `parentId` and the number of products on sale |
| GET | `/products` | Active products only. `search` (name), `categoryId` (with sub-categories), `minPrice`/`maxPrice` (price paid), `onSale`, `inStock`, `sort` (`Newest`, `PriceAsc`, `PriceDesc`, `Name`), `page`, `pageSize` ≤ 100 |
| GET | `/products/{id}` | Price, description, images, variants with **available** units; 404 for an inactive product |
| GET | `/governorates` | The 24 governorates accepted in an address |
| GET | `/delivery-methods` | Active methods: name, description, type, fee, free threshold, governorates served, delay text |

"Available" = stock − units in Pending orders (§6). Cost prices, SKUs, inactive products and other shops' data
are never returned.

**Pages** (`features/storefront/pages`): automatic home (D23: shop name, newest products, products on promotion),
catalogue with filters kept in the URL, product page with photos, options and quantity, 404 page.

## 3. Customer accounts (US-074/075)

A customer account belongs to **one shop** (D3, D13): the same email can be a customer of several shops, with a
separate account and password in each (Identity `UserName` = `{storeId}:{contact}`).

| Method | Path (`/api/v1/storefront/auth…`) | What |
|---|---|---|
| POST | `/register` | Step 1: name, email **or** phone, password → a 6-digit code is sent (10 min, 5 attempts, 60 s between codes, 5 codes max) |
| POST | `/verify` | Step 2: the code → account created **and** signed in |
| POST | `/resend-code` | New code for the same sign-up |
| POST | `/login` | Email or phone + password (account lockout after repeated failures) |
| POST | `/refresh` | New access token from the refresh cookie (rotated; a reused token ends every session) |
| POST | `/logout` | Revokes the refresh token, deletes the cookie |
| POST | `/forgot-password` | D27: a 6-digit code by email or SMS (same limits); the answer never says whether the account exists |
| POST | `/reset-password` | Code + new password → every session of the customer is closed |

All `/auth` endpoints are rate-limited. Sessions work like the merchant's (Phase 2): access token 15 min **in
memory**, refresh token in the HttpOnly cookie **`tunishop_customer_refresh`**, path `/api/v1/storefront/auth`, on the
shop's own address. Only hashes of passwords, codes and tokens are stored; none of them is ever logged. A blocked
customer (Phase 5 will let merchants block) cannot sign in or use a token.

Frontend: `features/storefront/customer/` — `/login`, `/register` (2 steps), `/forgot-password` (visitors only);
the session store `customer-session.ts` (one refresh at a time across tabs, Web Locks).

## 4. Cart (D26)

- **Visitor:** the cart lives in the browser (`localStorage`, key per shop) and holds **only** product id, variant id
  and quantity — never a price. Prices and availability are read from the API to display it (`useCartView`).
- **Customer:** the cart is on the server (`Carts` / `CartItems`, one cart per customer).
  At sign-in, the browser cart is **merged** into it (`POST /cart/merge`); lines that are no longer available are
  skipped and quantities are lowered to the stock, each change explained in a notice; then the browser cart is
  emptied.

| Method | Path (`/api/v1/storefront/cart…`) | What |
|---|---|---|
| GET | ` ` | Lines with today's price and availability, `problem` per line, `subtotal`, `canCheckout` |
| POST | `/items` | Add (product, variant when the product has options, quantity) |
| PUT | `/items/{id}` | Change the quantity |
| DELETE | `/items/{id}` | Remove the line |
| POST | `/merge` | Move the browser cart into the account |

Limits: **99 units per line, 50 different lines**. A line whose product was deactivated, whose variant disappeared or
whose quantity is above what is available gets a `problem` and blocks the checkout until it is fixed.
Page: `/cart` (`cart/CartPage.tsx`) — lines, quantity stepper, summary, delivery information, "Commander".

## 5. Checkout — cash on delivery only (US-043..045, D8)

`POST /api/v1/storefront/checkout` (customer only) with `idempotencyKey`, `addressId`, `deliveryMethodId`, `note`.

The server, in this order:
1. sends back the existing order if this `idempotencyKey` was already used (double click, network retry);
2. checks the address belongs to **this customer**, and the delivery method is **active**, of this shop, and
   **delivers to the address's governorate** (D28) — otherwise a 400 on the field;
3. in one database transaction, holding a per-shop lock (`pg_advisory_xact_lock`), so the stock check and the
   order number are right even with simultaneous orders:
   - reloads the cart and checks every line again (product active, variant chosen, quantity ≤ available) —
     otherwise 400 "Votre panier a changé…";
   - copies product names, options, SKUs and **prices read from the catalogue**;
   - computes subtotal, discount (0 until coupons, D24), delivery fee (0 from the method's free threshold), total;
   - gives the next number **of this shop** (first order `#1001`);
   - creates the order **Pending**, its first status line, and a **Payment** `CashOnDelivery` / `Pending`;
   - empties the cart.

Nothing sent by the browser decides a price, a fee or a shop. **No online payment exists** (no card data, no Stripe
or PayPal). Page: `/checkout` → `/order-confirmed/:number`.

The order keeps a **copy** of the customer, the address, the delivery method (name, delay text) and the prices,
so later changes to the catalogue, the address book or the delivery settings never change it.

## 6. Stock (D22)

- The stock itself is **not** decreased when an order is placed: it will be decreased when the merchant
  **confirms** the order (Phase 5), with a stock movement.
- Until then, the units of **Pending** orders are kept aside: **available = stock − units in Pending orders**,
  computed on the fly (`PendingQuantities`, no reservation table), per product and per variant.
- The storefront, the cart and the checkout all use this "available" number; the checkout checks it again inside the
  locked transaction, so two customers cannot both order the last unit.

## 7. Delivery methods (US-073, D23, D28)

Merchant screen `/dashboard/delivery` (permission `delivery.manage`: Owner, Administrateur) — API
`/api/v1/delivery-methods` (GET, POST, PUT `/{id}`, DELETE `/{id}`), at most 20 per shop, names unique per shop.

A method has: name, description, **type** (À domicile, Retrait en magasin, Point relais, Express — a label for now),
**carrier** (free text: own service, INTIGO, Aramex, Navex…; no integration), **fee**, optional **free delivery
threshold** (on the subtotal), **zones** (at least one governorate; the form groups them as Grand Tunis, Sahel,
Sfax, others), **delay** as min/max days (shown "2 à 4 jours"), **shown / hidden**, display order.
Checkout offers only the active methods serving the address's governorate. Without any active method, customers
cannot order (the screen warns about it).

## 8. Espace Client (US-046, 075–077)

| Method | Path (`/api/v1/storefront/account…`) | What |
|---|---|---|
| GET / PUT | `/me` | Profile; PUT changes the **name only** (the login email / phone cannot change yet) |
| GET / POST | `/addresses` | List (default first) / add — at most 10; the first one is the default |
| PUT / DELETE | `/addresses/{id}` | Edit (`isDefault: true` moves the mark) / delete (the newest remaining becomes default) |
| GET | `/orders` | The customer's orders, most recent first, paginated |
| GET | `/orders/{number}` | One order by its shop number: items, amounts, delivery, address, payment, status history |

Another customer's order or address answers **404**. Pages: `/account` → `/account/orders`,
`/account/orders/:number` (tracking in 5 steps), `/account/addresses`, `/account/profile`, logout.

## 9. Frontend routes (storefront, on `<shop>.localhost:5173`)

| Route | Page | Access |
|---|---|---|
| `/`, `/products`, `/products/:id` | Home, catalogue, product | everyone |
| `/cart` | Cart | everyone (ordering needs an account) |
| `/login`, `/register`, `/forgot-password` | Customer account | visitors only |
| `/checkout`, `/order-confirmed/:number` | Checkout, thank-you page | customer |
| `/account/orders`, `/account/orders/:number`, `/account/addresses`, `/account/profile` | Espace Client | customer |

Merchant side (on `localhost:5173`): `/dashboard/delivery`, `/dashboard/delivery/new`, `/dashboard/delivery/:id`.

## 10. Tables (migrations of Phase 4)

| Migration | Tables |
|---|---|
| `20261218013940_AddCustomerRegistrations` | `CustomerRegistrations` (sign-up steps; open sign-up unique per shop and contact) |
| `20261218021611_AddCartAndDeliveryMethods` | `DeliveryMethods`, `Carts`, `CartItems` |
| `20261218023528_AddOrders` | `Orders`, `OrderItems`, `OrderStatusHistory`, `Payments` |
| `20261218191528_AddDeliveryMethodDetails` | `DeliveryMethods`: type, carrier, free threshold, governorates (`text[]`), min/max days; old text delay removed (D28) |

All are tenant-owned (`StoreId`, filter, save interceptor). Carts, cart lines, orders, order lines, history and payments
point to their customer / cart / order with composite keys `(XId, StoreId)`; order lines point to the product with a
simple key set to `NULL` if the product is deleted (the line keeps its copy).
Order numbers are unique per shop; `(StoreId, CustomerId, IdempotencyKey)` is unique. Details: `database.md`.

## 11. Trying two shops locally

Browsers send `*.localhost` to your own computer, so no hosts-file change is needed.

1. Start the API (`dotnet run --project src/Web`, http://localhost:5000) and the frontend (`npm run dev`).
2. On **http://localhost:5173/register** create a first shop, subdomain `fashion` (codes are in the API console,
   lines `[DEV] E-MAIL NOT SENT`). Log out, then create a second shop `deco` with **another** email.
3. In each dashboard: add a category and a few products with stock, then **Livraison → Nouveau mode** (zone
   including your test governorate).
4. Open **http://fashion.localhost:5173** and **http://deco.localhost:5173** side by side: each shows only its own
   name, products and delivery methods.
5. On `fashion`, create a customer account (any email — the code is in the API console), add products, order.
   The order is `#1001`. On `deco`, the same email is **not** known: create a second account there; its first order
   is also `#1001`.
6. Check the isolation: being signed in on `fashion` does not sign you in on `deco` (separate cookie per address);
   `http://deco.localhost:5173/account/orders` never shows `fashion` orders; an unknown shop
   (`http://nothing.localhost:5173`) shows "Boutique introuvable".
7. Stock (D22): with a product of stock 1, order it on one account; another account now sees it out of stock.

The automated proof is in `tests/Web.IntegrationTests/Isolation/` (`StorefrontApiTests`, `CustomerAuthApiTests`,
`CustomerAccountApiTests`, `CartApiTests`, `CheckoutApiTests`, `DeliveryMethodsApiTests`), each with cross-shop tests.
