# CLAUDE.md — TUNIshop (Multi-Tenant SaaS E-Commerce Platform)

This file is the working agreement for this repository. Read it before any change.
Last updated: 2026-12-21 (Phase 6 done and approved: D36–D51; staff invitations D52–D53: backend approved (744 tests), frontend built; dashboard themes D54; homepage editor D55 done and approved (backend 772 tests, frontend 271 tests); platform logo and brand spelling "TUNIshop").

## 1. Project in one paragraph

TUNIshop is a multi-tenant SaaS: merchants (Commerçants) sign up, create a shop on a
subdomain (`fashion.tunishop.com`), manage products, orders, customers, staff and a
subscription plan. Shoppers buy on the shop's public storefront and pay on delivery.
A platform Super Admin manages shops, plans, subscriptions and monitoring.

## 2. Sources of truth (in priority order)

1. `Cahier_des_Charges_SaaS_Ecommerce.pdf` (the spec) — **always wins**.
2. `Product_Backlog_SaaS_Ecommerce.xlsx` — user stories US-001…US-071, MoSCoW, releases.
3. UML (Visual Paradigm use case + class diagrams) — **initial idea only**; corrected by §6.
4. Figma — visual reference. **If Figma conflicts with the spec, change the design to match the spec.**
   Exception: the storefront extras listed in §4.3 are kept even though the spec does not mention them.

If a new conflict appears, stop and ask. Never silently invent requirements.

## 3. Repository layout

```
E-commerce_plateforme/
├─ CLAUDE.md
├─ -E-commerce-backend/     .NET 10 — Jason Taylor Clean Architecture template (own git repo)
│  ├─ src/Domain            entities, enums, value objects, domain events (no dependencies)
│  ├─ src/Application       use cases (MediatR commands/queries), DTOs, validators, interfaces
│  ├─ src/Infrastructure    EF Core/PostgreSQL, Identity, JWT, tenancy, audit, email/SMS, storage
│  ├─ src/Web               minimal-API endpoint groups, middleware, ProblemDetails
│  ├─ src/AppHost, ServiceDefaults, Shared   Aspire (not used for now — see §8)
│  ├─ tests/                Domain.UnitTests, Application.UnitTests, Web.IntegrationTests (NUnit + Shouldly)
│  └─ docs/getting-started.md   local setup: user secrets, migrations, run, test
└─ E-commerce_app/          React 19 + TS + Vite + Tailwind v4 + shadcn/ui (own git repo)
```

Target structure inside the projects:

```
Backend  src/Application/Features/<Module>/{Commands,Queries,Dtos}/...
         src/Web/Endpoints/<Module>.cs          (one IEndpointGroup per module, /api/v1/...)
Frontend src/app/            router, providers (QueryClient, Auth, Tenant)
         src/components/ui/  shadcn primitives (do not edit by hand unless needed)
         src/components/shared/  reusable composed components (DataTable, StatCard, PageHeader...)
         src/features/<module>/{api,components,hooks,pages,schemas}
         src/layouts/        PlatformLayout, AuthLayout, DashboardLayout, AdminLayout, StorefrontLayout
         src/lib/            apiClient, auth/token handling, utils
         src/types/
```

## 4. Agreed decisions (decision log)

### 4.1 Business decisions
| # | Decision |
|---|---|
| D1 | **One tenant = one shop.** The `Tenant` entity is merged into `Store`; `StoreId` is the tenant key. |
| D2 | **Subscription payment is offline** (phone call / manual). No payment gateway. Flow: sign-up → `Trial` (14 days) → `Pending` (plan chosen, awaiting payment) → Super Admin confirms payment → `Active` → `Expired` / `Cancelled`; `Suspended` set by Super Admin. Renewal (US-057) = reminder notification + admin confirmation, not automatic charging. Remove `StripeAccountId`. |
| D3 | **Shoppers have real customer accounts** (separate from staff accounts). Guest browsing allowed; ordering requires an account. |
| D4 | **Module 12 = "Espace Client"** (customer account: sign-up, login, profile, addresses, order history). The spec skips number 12; we use it for this. **Confirmed.** Stories US-074…US-077. |
| D5 | Shop role "Super Admin" in the spec is renamed **Owner (Propriétaire / Commerçant)**. "Super Admin" means **only** the platform administrator. |
| D6 | **One React app** with areas: platform site, auth, merchant dashboard, super admin, storefront (shop resolved from subdomain). |
| D7 | Plans follow the spec: Starter 100 products / 2 users, Business 1 000 / 10, Enterprise unlimited. Prices from Figma: 110 / 300 / 400 DT per month. **Kept from Figma: 14-day free trial (no payment required) and monthly / yearly billing.** Trial limits: 14 days, 100 products, 2 users (same as Starter), whatever plan is chosen later. Yearly prices = 2 months free: 1 100 / 3 000 / 4 000 DT per year. Currency on the platform: TND (DT). |
| D8 | Payment for shop orders: cash on delivery only (spec 4.7.3). |
| D9 | MVP adjustments (backlog): US-019 variants → R1; US-038/039 coupons → R1; US-037 merged into US-017; add stories US-072 (configure homepage) and US-073 (configure delivery fees). **Accepted, pending review of `Product_Backlog_SaaS_Ecommerce_v2.xlsx`** (see its "Journal des modifications" sheet). |
| D10 | **Primary keys: `int`** (template default, kept by choice). Never expose sequential ids as an authorization mechanism: every access is checked against the current tenant. |
| D11 | **Roles: 5 fixed roles** (Owner, Administrateur, Gestionnaire Produits, Gestionnaire Commandes, Service Client) with permissions defined **in code** (`Permissions` + `RolePermissions` in Domain/Constants): **no `roles` / `permissions` / `RolePermission` tables**, even though spec §5 lists them (confirmed 2026-12-17). Roles are the `StoreRole` enum on `StoreMember`. No per-shop custom roles in the MVP. Matrix: see §6.1. |
| D12 | **No AutoMapper** (removed: vulnerable, commercial licence, unused). Map entities to DTOs by hand (static `FromEntity` / projection in queries). |
| D13 | **Customer accounts use ASP.NET Identity** (option A): one `ApplicationUser` per customer per shop; internal `UserName` = `<storeId>:<normalized email or phone>` (phone when the customer signs up with a phone only) so the same person can register in several shops; customer email/phone are unique **per shop** (`Customer` table), staff email/phone are unique **across the platform** (filtered unique indexes on `AspNetUsers`). |
| D14 | **Money = `decimal(18,3)`** for every amount (TND has 1000 millimes: 119.500 DT). Applied globally by an EF Core convention. |
| D16 | **Service Client "répondre aux messages"** (spec 4.3.2) = messages sent from the storefront **Contact form** + **order comments**. The Contact-form inbox is a small feature added in Phase 4/5 (permission `messages.reply`). |
| D17 | **Password recovery by channel:** email accounts get a reset **link** by email; **phone-only** accounts get a 6-digit **SMS code** (same protections as sign-up verification: hashed, expiring, limited attempts, resend cooldown). |
| D18 | **Registration = `PendingRegistration` first:** steps 1–2 store email/phone, password hash and code hash in a platform table; the `ApplicationUser`, `Store`, Owner `StoreMember` and trial `Subscription` are created only at step 3, in one transaction. No unverified or orphan account ever exists in `AspNetUsers`. |
| D19 | **Super Admin = full access, audited** (spec 4.3.2 "Accès total à toutes les fonctionnalités", approved 2026-12-17). The Super Admin opens a **support access** to any shop (`POST /api/v1/admin/stores/{id}/access`): a 15-minute access token for that shop, no refresh token, with the **Owner's permissions**. The SuperAdmin role is re-checked in the database on every request; opening the access and **every request** made with it are written to `AuditLog` before they run. Without a support access, the SuperAdmin role grants no shop permission. |
| D20 | **Catalogue rules (Phase 3, approved 2026-12-17):** **brands postponed** (US-085 stays Could/R2; no `Brand` entity yet); the **cost price** is returned only to roles with `products.write` (Owner, Admin, Product manager); images: **JPG/PNG only, 5 MB max, resized with SkiaSharp** (max 1600 px + 400 px thumbnail), files in a storage abstraction (local folder in development), never in PostgreSQL; **product limit enforced now** (trial / plan `MaxProducts`); categories: at most 5 levels, deletion refused while they have sub-categories or products; stock changes **only through stock movements** (no negative stock); when a product has variants its stock is the sum of the variants' stock. |
| D21 | **First variant takes over the product's stock ("Shopify way", approved 2026-12-18):** when the first variant is added to a product that already has stock without variant, that variant receives the stock; one `Adjustment` movement ("Stock du produit attribué à sa première variante") records it and the product total does not change. Later variants start with their own initial stock. Replaces the earlier rule "bring the stock to 0 before adding variants". |
| D22 | **Stock between ordering and confirmation (Phase 4, approved 2026-12-18):** the stock is still decremented only when the merchant confirms an order (US-036). To avoid selling the same unit twice, checkout uses the **available** stock = stock − units already in **Pending** orders (per product, or per variant), computed from the orders — no reservation table. An order leaving Pending (confirmed: stock decremented; cancelled: nothing to give back) stops counting. |
| D23 | **Phase 4 settings (approved 2026-12-18):** a small merchant **"Livraison"** screen is built now (US-073: fee, delay, active — extended by D28; permission `delivery.manage`); the **homepage is automatic** for now (shop name/logo, newest products, products on promotion); the homepage editor (US-072) comes later with the theme work. |
| D24 | **Coupons (US-038/039) move to Phase 5** with the merchant tools (approved 2026-12-18). Orders keep a `Discount` amount, 0 until then. |
| D25 | **Public storefront availability (approved 2026-12-18):** a shop's storefront (and its customer area) is open only when the shop is `Active` **and** its subscription is usable (trial not over, or paid period running — `Subscription.IsUsable`). Otherwise the API answers "Boutique momentanément indisponible" and nothing can be browsed or ordered. The merchant dashboard stays reachable. |
| D26 | **Ordering needs a customer account; the cart does not (Phase 4, approved 2026-12-18):** browsing is open to every visitor (D3). D3 is confirmed for ordering: no guest checkout (an account verified by a code limits fake cash-on-delivery orders and allows blocking a customer, US-033). A visitor can fill a cart **before logging in**: it is kept in the browser (product, variant, quantity only — never prices) and moved into the customer's server cart at login; prices and stock always come from the server. |
| D27 | **Customer password reset by code (Phase 4, approved 2026-12-18):** a storefront customer who forgot their password receives a **6-digit code by email or SMS** (10 minutes, 5 attempts, single use), signed with the shop's name — not an email link like merchants (D17). No reset page is needed on each shop's address; the security limits are the same. A reset closes every session of the customer. |
| D28 | **Delivery method details (Phase 4, approved 2026-12-18):** a delivery method has a **type** (À domicile, Retrait en magasin, Point relais, Express — a label for now: every type still asks the customer for an address; pickup without address and relay points come later), a **carrier** (free text, information only, no carrier integration), a **fee**, an optional **free delivery threshold** (fee = 0 when the order subtotal ≥ threshold; on the subtotal until coupons, D24), its **zones** (at least one of the 24 governorates; the merchant form groups them as Grand Tunis, Sahel, Sfax, others) and a delay as **min/max days** (shown as "2 à 4 jours"). Checkout offers only the active methods that deliver to the address's governorate, and the server checks it again. The merchant form is its own page (`/dashboard/delivery/new`, `/dashboard/delivery/:id`). |
| D29 | **Order status transitions (Phase 5, approved 2026-12-18):** Pending → Confirmed or Cancelled; Confirmed → Preparing or Cancelled; Preparing → Shipped or Cancelled; Shipped → Delivered or Returned (parcel refused); Delivered → Returned. Cancelled and Returned are final; no step can be skipped. Every change is written to `OrderStatusHistory` (previous and new status, date, author, optional note). |
| D30 | **Stock and payment on order changes (Phase 5, approved 2026-12-18):** stock is deducted **once**, when the order is confirmed (one `Out` movement per line, reference = order number). Cancelling a confirmed (or preparing) order restores the stock automatically; cancelling a Pending order gives nothing back (nothing was deducted). On a **return**, the merchant chooses "Remettre en stock" (checked by default) because items may be damaged. Payment (cash on delivery): Delivered → `Paid`; returned after delivery → `Refunded`; parcel refused (Shipped → Returned) → `Failed`; cancelled → `Failed`. All in one transaction with the status change. |
| D31 | **Order document = receipt, not a legal invoice (Phase 5, approved 2026-12-18):** a PDF "Bon de commande" (shop, order number and date, customer and delivery, item copies, totals, "Paiement à la livraison" and its status) generated from the order's copies with **QuestPDF** (Community license). No invoice number, no legal mentions, no VAT — a real invoice (numbering, tax ID) comes later when the rules are defined. Merchant: permission `orders.invoice`; customer: their own orders only. |
| D32 | **Notifications (Phase 5, approved 2026-12-18):** staff with `orders.read` get an in-app notification for each new order; the shop's email receives an email per new order (US-049); the customer receives an email when the order is confirmed, shipped, delivered or cancelled, and an SMS at confirmation when they have a phone (US-050). WhatsApp later (US-051, R3). Notifications are saved in the same transaction as the event (outbox), then sent in the background; a retry never creates a second one. Until a provider is connected, emails/SMS are printed in the API console (Development). |
| D33 | **Customer management (Phase 5, approved 2026-12-18):** `customers.read`: list, search, file with contacts, order history and total spent (sum of Delivered orders). `customers.manage`: change the name only (email/phone are the login and are never changed by the merchant), block / unblock with a required reason (a blocked customer cannot log in or order), internal notes — each dated with its author, never visible to the customer (`CustomerNote` table; the old `InternalNotes` column stays unused). |
| D34 | **Coupons stay in Phase 5, done last (approved 2026-12-18)** (US-038/039, D24). Phase 4 questions approved: cart limits 99 per line / 50 lines; Pending orders keep their stock until confirmed or cancelled (no expiry); with coupons the free-delivery threshold is compared **after** the discount. The contact-form inbox (D16) is postponed. |
| D35 | **Coupons (Phase 5, step 5.6, built 2026-12-19, confirmed with Phase 5):** a code per shop (3–30 letters, digits, `-` or `_`, stored in capitals, unique in the shop; the same code may exist in another shop). Type `Percentage` (0.01–100 %, rounded to the millime) or `FixedAmount` (TND, never more than the subtotal). Optional first / last day (shop days, both included), optional maximum number of uses, active switch. **One code per order**, applied to the items' subtotal; the free-delivery threshold is compared after the discount (D34). The server checks the code again and counts one use **when the order is placed**, in the same transaction and under the shop's checkout lock (so two customers cannot both take the last use); a replayed checkout does not count twice; cancelling or returning the order does **not** give the use back. The order keeps a copy of the code (`Orders.CouponCode`). A coupon already used cannot be deleted (switch it off instead). Managed with `coupons.manage` (Owner, Administrator). |
| D36 | **Merchant KPIs (Phase 6, approved 2026-12-19, US-052…054):** *Chiffre d'affaires* = sum of the totals (what the customer paid, delivery and discount included) of **Delivered** orders, dated by their delivery day (the `OrderStatusHistory` row → Delivered); a Returned order is not counted. *Commandes* = orders placed in the period, except Cancelled. *Produits vendus* = units of the lines of Delivered orders (same dating as revenue). *Clients* = customer accounts of the shop (+ new accounts in the period). Days are the shop's time zone. Always from the orders' stored copies (prices, names), never from current product prices. |
| D37 | **User limit (Phase 6, approved):** the Owner counts; `Invited` and `Active` members count; `Disabled` members and the Super Admin's support access do not. Starter / trial (2 users) = the Owner + 1 staff member. |
| D38 | **Staff invitations stay out of Phase 6 (approved):** the user-limit rule and its tests are built now; the invitation feature (US-010–012, later) must call it. |
| D39 | **Trial or subscription over = read-only dashboard (approved; refines D25):** the storefront stays closed (D25). The team can still sign in and READ everything, but every shop change is refused (403, code `subscription_inactive`) except the subscription endpoints (`subscription.manage`). No shop data is ever deleted. |
| D40 | **Suspended shop (approved, US-060):** storefront closed (503), and every shop-permission request of its team is refused (403, code `store_suspended`, explanatory French message). Sign-in still works so the message can be shown; the Super Admin's support access (D19) still works. `Stores` keeps the suspension date, author and reason; suspension and reactivation are audited. Shop suspension (`Store.Status`) and subscription status are separate. |
| D41 | **Renewal and plan change (approved):** a request is a NEW `Subscription` row (`Pending`) that never interrupts the running period. On payment confirmation: same plan as the running paid period = starts when that period ends (renewal); a different plan = starts at confirmation and the old period stops then; from a trial (or nothing running) = starts at confirmation and the trial ends. No proration, no refund (money is handled offline). One `Pending` request per shop. |
| D42 | **Plan changes never affect existing subscriptions (approved):** each subscription keeps a copy of the plan's name, price for its period and limits, taken when it is requested. A deactivated plan cannot be chosen; running subscriptions on it continue. Plans are never deleted. |
| D43 | **Cancellation (approved, US-058):** only a running paid period can be cancelled; it stays active until its end date, then becomes `Cancelled`; a confirmation email is sent. A `Pending` request can be withdrawn. A cancellation cannot be undone (MVP). |
| D44 | **Reminders (approved, US-057 / US-078):** in-app + email to the Owner 3 days and 1 day before the trial ends, 7 days and 1 day before a paid period ends (not when the next period is already paid or a cancellation was requested). A background task checks every hour and also closes ended periods (`Expired`, or `Cancelled` after a cancellation). |
| D45 | **`Subscription.Suspended` is not used (approved):** shop suspension belongs to `Store.Status` only (D40). The enum value stays for compatibility; no data change. |
| D46 | **One free trial per shop (approved):** created once with the shop (D18), never by an endpoint; a filtered unique index allows one trial row per shop. One trial per person is a possible later rule. |
| D47 | **Monitoring (approved, US-062, Could/R3):** real values only — API process CPU and memory (whole API, not per shop), PostgreSQL database size; per shop: image storage size, product / order / customer counts, request count since the API started (in memory, reset on restart). Nothing is estimated or invented; missing integrations are documented. |
| D48 | **System logs (approved, US-063):** Warning and Error logs are also written to a `SystemLogs` table (date, level, category, message, shop when known), with secrets removed, kept 30 days, readable by the Super Admin with filters (shop, date, level) and pages. |
| D49 | **Audit (approved, US-064…067):** changes to the main business records are recorded automatically with old and new values of the changed fields (passwords, hashes, codes and tokens never); a deletion keeps a copy of the deleted record's non-sensitive fields; logout and order creation are recorded; Owner / Administrator (`audit.read`) read their own shop's log, including the Super Admin's support-access lines; the Super Admin reads everything; audit rows cannot be updated or deleted (application and database). |
| D50 | **Platform permissions (Phase 6):** `platform.*` codes in code (`PlatformPermissions`, same idea as D11), all granted to the `SuperAdmin` role, re-checked against the database on every request (never the token alone). A new shop permission `subscription.read` (every role) lets the team see the subscription state and limits; `subscription.manage` stays Owner only. |
| D51 | **Storefront audience and loyalty (Phase 6, decided by the user 2026-12-19, from the analytics mock-up):** the storefront sends one "page view" per page (`POST /api/v1/storefront/visits`) with a random visitor id kept by the browser and, on a product page, the product id. Stored: one row per visitor and shop day (visits, page views, first/last seen) and one row per product, visitor and day (unique product views). No IP address, no account, no name. Dashboard: *visiteurs en ce moment* (seen in the last 5 minutes), today's visits / orders / ordered amount against yesterday at the same time, visits in the KPIs, the KPIs of the previous period of the same length with the change in %, the most viewed products, the most loyal customers (Delivered orders, then amount spent). **Not built (user's choice):** returning-customer rate, abandoned / active carts, expenses and net profit, funnel steps before the cart. Overrides the §4.3 removal of the "visitors" cards. |
| D52 | **Staff invitations and team (US-010–012, decided by the user 2026-12-20):** the Owner invites any role except Owner; an **Administrator** invites, resends, revokes, disables and removes only the roles **below** Administrator (product manager, order manager, customer service); nobody acts on their own access; the Owner is never disabled or removed. Invitation = a **single-use link** for email and SMS (32-byte random token, only its SHA-256 stored, put in the URL fragment `#token=`, never logged), **valid 7 days**, resend after 1 minute, 5 sends max (a resend gives a new link, the old one stops working). Accepting: an existing staff account with the same contact gives its password (lockout applies, no second account); otherwise a new account is created (contact verified by the link). The shop and the role always come from the invitation. Removing a member deletes the membership only, never the account. A **switch shop** endpoint (`POST /api/v1/auth/switch-store`) lets an account with several shops open another one after the same active-membership check. A failed email/SMS send rolls everything back (503). |
| D53 | **Seats (user limit) with invitations:** used = Owner + active members (+ legacy `Invited` rows) + pending invitations not yet expired, checked under the shop's `Limits` lock on invite, on resend of an expired invitation and on re-enable. On **accept**, only the members are counted (the invitation already holds its seat): after a downgrade, pending invitations above the new limit cannot be accepted, and nobody already in the team is removed. Revoked, expired and accepted invitations, disabled and removed members free their seat. |
| D54 | **Dashboard theme and shop shortcuts (user, 2026-12-21):** the merchant dashboard has two colour themes, **blue** (default) and **grey**, chosen with a toggle switch in the top bar and remembered in the browser (`localStorage`, a convenience only). The theme sets CSS variables (`--dash-*`, and `--primary` for grey) on `<html>` while the dashboard is open. The "today" header is a dark card in the theme colour; bars and curves use the theme. The account chip at the top right is the shop switcher: its menu lists the account's active shops (switch shop, D52); the top bar has a shop icon opening the shop's storefront in a new tab. |
| D55 | **Homepage editor (US-072, approved by the user 2026-12-21):** dashboard page "Page d'accueil" (`themes.manage`: Owner, Administrator). Sections **Slider, Produits vedettes, Promotions, Nouveautés**, each shown or hidden and ordered; "Parcourir par catégorie" (US-083) later. **Slider:** up to 5 slides, each one image or a **collage of 2 or 3 images** side by side ("Type de mise en page"; images picked among uploads and the shop's product photos, which are copied into the banner images) (image JPG/PNG 5 MB, resized to 1920 px; optional title, text, button; the text block is placed far left, left, centre, right or far right — left by default; "Partie de l'image à garder" (haut / centre / bas, centre by default) chooses what the banner keeps when it crops the photos (banner ≈ 1920 × 720 on a computer); long words wrap, long texts are cut after a few lines and a long button label is shortened, so nothing overflows). A button leads **inside the shop only** (catalogue, promotions, a category or a product); a deleted or hidden target falls back to the catalogue. **Produits vedettes:** up to 12 products picked and ordered; visitors see the active ones. **Promotions: automatic** (promo price, newest first, 8). Publishing replaces the whole page (audited `Homepage.Updated`); a shop that never published keeps the automatic page (D23). Once published, a soft-grey switch "Revenir à la page automatique" shows the automatic page again without losing the merchant's page (`Stores.UsesAutomaticHomepage`; turning it off or publishing puts the own page back online; audited). Unused banner images are deleted (at once when a slide is removed, after 24 h when never published; 30 per shop max). Colours, fonts, logo and banner (US-046/047/048) come later. See `-E-commerce-backend/docs/homepage.md`; frontend: `features/homepage/` (editor + preview), `storefront/pages/HomeSlides.tsx`. |
| D15 | **Phase 1 scope = option B**: Phase 1 delivers only what authentication needs (platform entities, Identity/members, permissions, tenancy infrastructure, migration, isolation tests). Catalogue, sales, storefront and notification entities are added at the start of their own phases, each with its own migration. |

### 4.2 Authentication & sign-up
- Merchant sign-up (3 steps, per Figma, corrected): (1) email **or** phone + password → (2) 6-digit code sent by **email or SMS** (user's choice of channel) → (3) full name, shop name, subdomain. **No role dropdown** — whoever signs up becomes the shop Owner.
- Login with **email or phone** + password (add the phone option to the Figma login screen).
- Tokens: JWT access token ~15 min (`sub`, `store_id`, platform roles only); refresh token = 256-bit random value in an **HttpOnly SameSite=Strict cookie**, stored as SHA-256 hash, rotated on every use, reuse revokes all sessions. Shop role and permissions are **re-loaded from the database on every request** (never trusted from the token).
- The template's `MapIdentityApi` endpoints and cookie login are **removed** (they created unverified accounts without a shop).
- Forgot / reset password by email link (US-005).
- Same rules apply to customer accounts on a storefront (scoped to that shop), with these differences: customer sign-up has 2 steps (name + email or phone + password → code; the customer is signed in when the code is verified), the customer refresh cookie is `tunishop_customer_refresh` on path `/api/v1/storefront/auth` of the shop's own address, and password reset uses a code (D27).

### 4.3 Figma vs spec — what changes in the designs
- **Product reviews: NOT in the MVP (decided by the user 2026-12-21, maybe later).** 
- **Kept although not in spec (storefront extras):** "You might also like", newsletter subscription, "Browse by …" section (made generic: browse by category/collection, not fashion-only), filters by colour and size, brands. These are planned *after* the core R1 stories.
- **Removed / changed to follow the spec:** "Total Visitors" and "Active now" cards (brought back by D51) (dashboard KPIs = revenue, orders, products sold, customers — spec 4.15); "Country" customer column; Business plan "100 users" → 10. (The 14-day free trial and monthly/yearly toggle are **kept**.)
- **Platform name and logo:** the platform name is always written **TUNIshop** (capital T-U-N-I, then "shop") in everything people read: pages, emails, SMS, PDFs, docs. Code names stay as they are (`TuniShopLogo`, namespaces), and addresses stay lower case (`tunishop.com`). The logo is the blue bag with the rising arrow (`E-commerce_app/public/tunishop-logo.png`, favicons `favicon-32/64.png`, `apple-touch-icon.png`), shown by `components/shared/TuniShopLogo.tsx` next to the "TUNIshop" wordmark in the dashboard, Super Admin, sign-in pages and platform header. A shop's storefront shows the merchant's brand, not TUNIshop's (only the "propulsée par TUNIshop" line).
- **Branding:** the storefront shows the merchant's own name, logo, colours and fonts (Module 13). "SHOP.CO" in Figma is placeholder content only. Prices always use the shop's currency (no `$`/`dt` mix).
- **Missing screens** (products, categories, orders, order detail, users & roles, store settings, theme, coupons, stock, checkout, customer account, order confirmation, super-admin stores/plans/logs) are designed by Claude **following the existing Figma patterns** (dashboard: sidebar + top bar + stat cards + filterable tables + status pills; storefront: black/white, bold display headings, rounded product cards).
- The "Grocery cart system" use case diagram (with "Process payment") is a leftover template and is ignored.

## 5. Multi-tenancy rules (non-negotiable)

- Shared database, shared schema, `StoreId` on every tenant-owned table (`ITenantOwned`).
- The current tenant (`ITenantContext`) is resolved **server-side**:
  - back-office & customer APIs → from the authenticated user's `store_id` claim, **checked against the user's membership** (or, for a Super Admin support access, against the SuperAdmin role in the database — D19);
  - public storefront → from the request host (subdomain).
  - A tenant id sent in a body/query/header is **never trusted** on its own.
- EF Core **global query filters** on every `ITenantOwned` entity. Disabling them (`IgnoreQueryFilters`) is allowed only in Super Admin code paths and must be commented.
- A SaveChanges interceptor stamps `StoreId` on insert and **throws** if an entity's `StoreId` differs from the current tenant.
- Implementation and rules: `-E-commerce-backend/docs/multi-tenancy.md`. Shop creation and Super Admin actions call `ITenantContext.SetStore(id)` with a server-verified id only.
- Unique constraints are per shop: `(StoreId, Sku)`, `(StoreId, Code)` for coupons, `(StoreId, Email)` for customers, etc.
- Every new feature with tenant data needs an integration test proving shop A cannot read or write shop B's data (US-068).

## 6. Domain model (replaces the generated entities and `InitialCreate`)

Corrections to the class diagram: `Tenant`, `Permission`, `Roles` were copies of `Coupon` — rebuilt; unlinked classes get relations; cart lines added; category hierarchy added; all money is `decimal` (`numeric(18,3)`, D14); statuses are enums; entity names are English (`Panier` → `Cart`).

- **Platform:** `Plan` (name, monthly price, yearly price, max products, max users; null = unlimited), `Store` (name, subdomain unique, logo, favicon, description, address, phone, email, currency, language, timezone, status), `Subscription` (store, plan, billing period Monthly | Yearly, status Trial | Pending | Active | Expired | Cancelled | Suspended, trial end, start/end dates, confirmed-by, confirmed-at), `AuditLog` (store nullable, user, action, entity type/id, old/new values JSON, ip, timestamp), `RefreshToken`.
- **Identity:** `ApplicationUser` (Identity: email, phone, password hash, status, kind = Staff | Customer | PlatformAdmin). `StoreMember` (user, store, role, status) for staff. `Customer` (store, user, name, phone, addresses, blocked + reason, internal notes).
- **RBAC:** permissions are code constants (e.g. `products.write`, `orders.status.update`); roles: Owner, Administrateur, Gestionnaire Produits, Gestionnaire Commandes, Service Client; the static class `RolePermissions` maps them (no tables, D11). Platform role: `SuperAdmin` (an ASP.NET Identity role). It grants no shop permission by itself; inside a shop it acts with the Owner's permissions only through an audited support access (D19).
### 6.1 Permission matrix (spec 4.3.2; Owner = the merchant who owns the shop, Admin = their manager)

| Permission | Owner | Admin | Products | Orders | Customer service |
|---|:-:|:-:|:-:|:-:|:-:|
| `dashboard.view` (KPIs incl. revenue) | ✓ | ✓ | | | |
| `store.settings.manage`, `themes.manage` (incl. homepage), `pages.manage`, `delivery.manage`, `newsletter.manage` | ✓ | ✓ | | | |
| `members.manage`, `audit.read` | ✓ | ✓ | | | |
| `subscription.manage` | ✓ | | | | |
| `products.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `products.write`, `categories.write` (incl. brands), `inventory.manage` | ✓ | ✓ | ✓ | | |
| `coupons.manage` | ✓ | ✓ | | | |
| `reviews.moderate` | ✓ | ✓ | | | ✓ |
| `orders.read`, `orders.comment` | ✓ | ✓ | | ✓ | ✓ |
| `orders.status.update`, `orders.invoice` | ✓ | ✓ | | ✓ | |
| `customers.read` | ✓ | ✓ | | ✓ | ✓ |
| `customers.manage` (edit, block, notes), `messages.reply` | ✓ | ✓ | | | ✓ |

Rules: one Owner per shop (DB unique index); nobody is invited as Owner; the Owner cannot be demoted or disabled. Super Admin in a shop (support access, D19) = Owner column, every request audited.

### 6.2 Other entities
- **Catalogue:** `Category` (parent nullable), `Brand`, `Product` (sku, name, short/long description, price, promo price, cost price, stock qty, alert threshold, main image, status), `ProductVariant` (size, colour, material, sku, price override, stock), `ProductImage`, `StockMovement` (in/out/adjust, reason, reference).
- **Sales:** `Cart` + `CartItem`, `Order` (number, customer, shipping info, delivery method & fee, subtotal, discount, total, status enum, payment method = CashOnDelivery), `OrderItem` (product/variant snapshot, unit price, qty), `OrderStatusHistory`, `OrderComment`, `Payment`, `Coupon` (code, type % / fixed, value, start/end, max uses, used count), `DeliveryMethod` (standard / express, fee, delay).
- **Storefront & content:** `Theme` (colours, typography, logo, banner), `Page` (slug, title, content — about, CGV), `HomepageSection` (slider, featured, promotions), `ProductReview`, `NewsletterSubscriber`.
- **Notifications:** `Notification` (store, recipient user or customer, channel email/SMS/WhatsApp, type, status, sent at).

Order statuses (spec 4.5.1): `Pending, Confirmed, Preparing, Shipped, Delivered, Cancelled, Returned` with an explicit allowed-transition table. Stock is decremented on confirmation and restored on cancel/return.

## 7. Coding conventions

### Backend (.NET)
- Keep the template's Clean Architecture and conventions (MediatR, FluentValidation, ProblemDetails, `IEndpointGroup`). Reuse before adding.
- One feature = one folder: `Command`/`Query` + `Handler` + `Validator` + DTO. Business rules live in Domain/Application, never in endpoints.
- DTOs in/out of the API — never expose entities. Validate every input with FluentValidation.
- Async all the way, pass `CancellationToken`. Use `decimal` for money, `DateTimeOffset` UTC for time.
- Database changes **only through EF Core migrations** (`dotnet ef migrations add <Name> -p src/Infrastructure -s src/Web`). Never `EnsureCreated`/`EnsureDeleted`.
- API: `/api/v1/<resource>`, plural nouns, standard verbs, paginated lists (`page`, `pageSize`, `total`), errors as ProblemDetails.
- Auth: ASP.NET Identity for hashing; JWT access token (~15 min) + rotating refresh token (stored hashed, revoked on logout, reuse detection). Authorization via permission policies.
- Audit critical actions (logins, data changes, deletions, order creation/status) through an interceptor/service — US-064..067.
- No secrets in committed files: use `dotnet user-secrets` locally and environment variables elsewhere.

### Frontend (React)
- TypeScript strict; no `any` unless justified in a comment. Path alias `@/`.
- Server state with **TanStack Query**; forms with **react-hook-form + zod**; tests with **Vitest + Testing Library**.
- Reuse shadcn/ui primitives; build composed components in `components/shared` instead of copying markup. Tailwind only (no new `.css` files except `index.css` theme tokens).
- Responsive by default (mobile-first). Accessible labels on every form control.
- UI text in **French** (project language); code, identifiers and comments in **English**.
- Prettier + ESLint + Husky/lint-staged already configured — keep them passing.

## 8. Environment

- Development runs **without Docker** for now: the Web API runs directly (`dotnet run --project src/Web`) against a local PostgreSQL. The Aspire AppHost is left in place but not used; Dockerisation is postponed.
- Frontend: `npm run dev` in `E-commerce_app`. Storefront subdomains in dev: `<shop>.localhost:5173`.
- Claude cannot run commands on the developer's machine: after each change, the developer runs the build/test commands Claude gives and reports the output.

## 9. Working rules

- Work in phases; implement **one feature at a time**. For each: explain what and why, list files to create/modify, write the code, give the commands to build/test, explain how to verify.
- Never overwrite or delete existing files without saying so first. Ask before any major architectural change.
- Explain decisions simply — the developer is learning.
- Flag ambiguous or missing requirements instead of assuming.
- Never ask for or store passwords/credentials.

## 10. Roadmap

0. **Foundations:** fix template leftovers (`#if UseApiOnly`, AppHost config), move secrets to user-secrets, migrations instead of EnsureDeleted, restrict CORS, add test projects; frontend cleanup, folder structure, API client, TanStack Query/RHF/zod/Vitest.
1. **Domain model & tenancy (scope B, D15):** ✅ done — platform entities, Identity/members/permissions, tenant context + resolver, query filters, save interceptor, `InitialCreate` on `tunishop_dev`, PostgreSQL isolation tests on `tunishop_tests` (US-068). See `docs/database.md`, `docs/multi-tenancy.md`.
2. **Auth & shop creation:** ✅ done (approved 2026-12-17) — US-001, 002, 004–007, 013, 064 (+ email/SMS verification, Super Admin support access D19). Staff invitations (US-010–012) moved to the dashboard work. See `docs/authentication.md`, `docs/phase-2-report.md`.
3. **Catalogue:** ✅ done (approved 2026-12-18: one product page for details and edit; `features/catalogue/` grouped by sub-module) — US-014–019, 035, 017 (D20, D21): categories, products, variants, images (SkiaSharp, local storage), stock movements and alerts; back-office layout from Figma. US-036 (stock decrement on sale) comes with Orders; US-008 (shop information) with store settings. See `docs/catalogue.md`, `docs/phase-3-report.md`.
4. **Storefront, cart, checkout, Espace Client:** ✅ done (approved 2026-12-18) — US-040–042, 025–030, 043–046, 073 (delivery screen, D28), 074–077 (Module 12); automatic homepage (D23); available stock (D22); availability rule (D25); cash on delivery only. Coupons → Phase 5 (D24); homepage editor US-072 and brands later. See `docs/storefront.md`, `docs/phase-4-report.md`.
5. **Orders, customers, notifications, receipts, coupons:** ✅ done (approved 2026-12-19, D29–D35) — US-020–024, 031–034, 036, 049, 050, 038–039. See `docs/phase-5-report.md`.
6. **Subscriptions, super admin, KPIs, audit, monitoring:** ✅ done (approved 2026-12-20, D36–D51) — US-052–067, 078: plans, subscriptions with offline payment, limits, suspension, Super Admin area (`/admin`), merchant dashboard with audience (D51), audit log, monitoring and system logs. See `docs/saas.md`, `docs/phase-6-report.md`.
7. **Storefront extras** (§4.3), then remaining R2, then R3.

## 11. Open items
- **Phase 6 leftovers:** staff invitations — done (D52–D53, migration `AddStaffInvitations`; pages `/dashboard/team` and `/invitation`); real email / SMS providers (D32); retention purge of `StoreVisits` / `ProductViews`; a privacy-notice line about the storefront visitor id (legal check per shop).
- Product images in production: a persistent folder on one server, or a cloud storage (S3, Azure Blob…) behind `IFileStorage` — to choose before deployment (D20).
- Customers cannot yet change the email / phone they log in with (a verification code to the new contact is needed); proposed for after Phase 4.
- **Future (small):** a friendlier error page for the dashboard and the storefront (React Router `errorElement`) instead of the default "Unexpected Application Error" screen.
- **Future (could add, not planned in a phase yet):** best sellers on the storefront — a "Meilleures ventes" home section and/or a "popular" sort, ranked by units sold in **confirmed or delivered** orders (not Pending) over a period (e.g. 30 days). Needs Phase 5 order confirmation first. Related: US-054 (merchant dashboard "produits les plus populaires", R2) and US-072 (manual "produits vedettes").
- Real legal invoice (number sequence, tax ID, legal mentions, VAT if any): rules to define before it replaces the receipt (D31).
- Email / SMS / WhatsApp providers: to choose before production (D32 messages are queued and printed in the console until then).
- Review of backlog v2 (D9 changes, new stories US-072…US-085).
- Email and SMS providers: **development placeholders first** (`IEmailSender` / `ISmsSender` that log the message and code to the console); real providers chosen before production.
