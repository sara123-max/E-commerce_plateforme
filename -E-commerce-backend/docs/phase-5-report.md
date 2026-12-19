# Phase 5 — Orders, customers, notifications, receipts, coupons: final report

Date: 2026-12-19. Scope: brief "PHASE 5" (merchant order management, customers, notifications, order documents, coupons).
Decisions: CLAUDE.md **D29–D34** (approved during the phase) and **D35** (coupons, built in step 5.6 — §12 asks for your approval).
Status: **delivered, waiting for your approval.** Phase 6 has not been started.

## 1. Features implemented

| Area | Backend | Frontend (dashboard unless said) |
|---|---|---|
| Order list (US-020/021) | Paged list with search (number, name, phone, email), status, date range (shop days), counts per status | `/dashboard/orders`: status tabs with counts, search, dates; ⋮ menu beside each status: next step, cancel, return, details |
| Order details (US-022) | Full order: customer, address, delivery, lines, totals, payment, history, stock state | `/dashboard/orders/:number`: progress stepper + "Étape suivante" in one card, lines and totals ("Réduction (CODE)"), customer, history |
| Status workflow (US-021/031–034, D29) | Allowed moves only; the expected current status is sent, a concurrent change → 409; history with author | Status pills in the exact colours you chose; confirm dialog per move, in the target status colour |
| Stock and payment (US-036, D30) | Stock deducted once at confirmation (one `Out` movement per line); given back on cancellation after confirmation; on return if "Remettre en stock"; payment follows the status | Dialog explains the consequence (stock, payment); return dialog with "Remettre en stock" checked by default |
| Order comments (US-023) | Internal comments with author and date, never shown to the customer | Comments panel on the order page |
| Customers (US-024, D33) | List (search, active / blocked, sort), file (contacts, addresses, statistics, total spent = delivered orders), order history, rename, block / unblock with a reason, internal notes | `/dashboard/customers` (KPI cards, filters), `/dashboard/customers/:id` (file, orders, notes, dialogs) |
| Notifications (US-049/050, D32) | Outbox: in-app for staff with `orders.read`, email to the shop on each new order, emails to the customer (confirmed, shipped, delivered, cancelled), SMS at confirmation; background sender with retries | Bell in the dashboard header: unread count (refreshed every 30 s), list, "Tout marquer comme lu" |
| Receipt (D31) | PDF "Bon de commande" (QuestPDF, Community license), merchant (`orders.invoice`) and customer (own orders) | "Télécharger le bon de commande" on the merchant order page and in Espace Client |
| Coupons (US-038/039, D35) | CRUD for `coupons.manage`; customer check of a code; applied and counted inside the locked checkout | `/dashboard/coupons` (list, create / edit dialog, delete if never used); storefront checkout: "Code promo" field, discount line, removable |

Not done, as required by the brief: subscriptions, Super Admin dashboard, platform analytics, advanced reporting, marketing,
online payment gateways, new storefront or catalogue features. The contact-form inbox (D16) is postponed (D34).

## 2. Files created and modified

Backend (`-E-commerce-backend`) — **created**:
- Domain: `Entities/OrderComment.cs`, `CustomerNote.cs`, `Notification.cs`, `Coupon.cs`; `Enums/NotificationChannel.cs`,
  `NotificationType.cs`, `NotificationStatus.cs`; `OrderWorkflow` (allowed moves); `ConflictException`
- Application: `Features/Orders/MerchantOrders.cs`, `ChangeOrderStatus.cs`, `OrderComments.cs`, `OrderReceipts.cs`;
  `Features/Customers/MerchantCustomers.cs`, `CustomerNotes.cs`; `Features/Notifications/` (`OrderNotifier`,
  `NotificationDispatcher`, `InAppNotifications`); `Features/Coupons/Coupons.cs`; `IOrderReceiptRenderer`
- Infrastructure: configurations `OrderComment`, `CustomerNote`, `Notification`, `Coupon`; `Notifications/NotificationOutbox.cs`;
  `Documents/QuestPdfOrderReceiptRenderer.cs`; 4 migrations (§4)
- Web: `Endpoints/Orders.cs`, `Customers.cs`, `Notifications.cs`, `Coupons.cs`
- Tests: Domain `OrderWorkflowTests`, `CustomerManagementTests`, `NotificationTests`, `CouponTests`; integration
  `OrderApiTestBase`, `MerchantOrdersApiTests`, `CustomersApiTests`, `NotificationsApiTests`, `OrderReceiptsApiTests`, `CouponsApiTests`
- Docs: `docs/phase-5-report.md`

Backend — **modified**: `Order.cs` (status change, stock flags, comments, coupon code), `Payment.cs` (follows the order),
`Customer.cs` (rename, block / unblock, notes), `Checkout.cs` (notifications, coupon), `StorefrontCheckout.cs` (coupon check),
`StorefrontAccount.cs` (receipt), `OrderConfiguration.cs`, `ApplicationDbContext` + `IApplicationDbContext`, `appsettings.json`
("Notifications"), `Directory.Packages.props` + `Infrastructure.csproj` (QuestPDF), test factories (background sender off),
`EfModelTests`, `docs/database.md`. `Domain/Enums/CouponType.cs` already existed and was kept unchanged.

Frontend (`E-commerce_app`) — **created**: `features/orders/*` (api, labels, icons, `OrderStatusPill`, `OrderProgress`,
`OrdersPage`, `OrderDetailPage`, `OrderStatusDialog`, `OrderRowActions`, `OrderComments`, tests), `features/customers/*`,
`features/notifications/*`, `features/coupons/*`, `lib/download.ts`, `storefront/checkout/coupon-rules.ts` (+ test).
**Modified**: `lib/api-client.ts` (`getFile`), `lib/permissions.ts`, `components/shared/StatusPill.tsx` (`info`),
`layouts/DashboardLayout.tsx` (bell, softer stock badge), `layouts/dashboard-nav.ts` (Commandes, Clients, Coupons),
`app/router.tsx`, storefront `CheckoutPage` (promo code), storefront `orders-api.ts`, account `OrderDetailPage` (receipt),
`test/fake-api.ts`. Root `CLAUDE.md`: D29–D35.

## 3. API endpoints added

| Group | Endpoints | Access |
|---|---|---|
| `/api/v1/orders` | `GET`, `GET status-counts`, `GET {number}` | `orders.read` |
| | `POST {number}/status` | `orders.status.update` |
| | `GET {number}/comments` / `POST {number}/comments` | `orders.read` / `orders.comment` |
| | `GET {number}/receipt` (PDF) | `orders.invoice` |
| `/api/v1/customers` | `GET`, `GET {id}`, `GET {id}/orders`, `GET {id}/notes` | `customers.read` |
| | `PUT {id}` (name), `POST {id}/block`, `POST {id}/unblock`, `POST {id}/notes` | `customers.manage` |
| `/api/v1/notifications` | `GET`, `GET unread-count`, `POST {id}/read`, `POST read-all` | signed-in staff, own notifications only |
| `/api/v1/coupons` | `GET`, `POST`, `PUT {id}`, `DELETE {id}` | `coupons.manage` (Owner, Administrator) |
| `/api/v1/storefront/checkout` | `POST coupon` (check a code on the cart) | customer of the shop |
| `/api/v1/storefront/account` | `GET orders/{number}/receipt` (PDF) | customer, own orders only |

Every merchant endpoint takes the shop from the signed-in member's token and keeps the tenant filter on; an id or number
of another shop answers 404. No endpoint reads a `StoreId` from the body, the query string or the frontend.

## 4. Database changes and migrations

| Migration | Change |
|---|---|
| `20261218221338_AddOrderManagement` | `Orders` + `StockDeductedAt`, `StockRestoredAt`; new table `OrderComments` |
| `20261218234037_AddCustomerManagement` | new table `CustomerNotes` (the old `Customers.InternalNotes` column is kept, unused — no data deleted) |
| `20261219010259_AddNotifications` | new table `Notifications` (+ unique `(StoreId, DedupeKey)`, index for the sender) |
| `20261219041219_AddCoupons` | new table `Coupons` (unique `(StoreId, Code)`, 3 checks); `Orders` + `CouponCode` |

Each one was generated by you with `dotnet ef migrations add`, read by me before you applied it, and only **adds**
what is listed: nothing dropped, renamed or rewritten. Applied with `dotnet ef database update`; no `EnsureCreated`,
no database deleted. Details: `docs/database.md`.

## 5. Order workflow (D29)

```
Pending ──► Confirmed ──► Preparing ──► Shipped ──► Delivered
   │            │             │            │            │
   └────────────┴─────────────┴──► Cancelled └──► Returned ◄┘
```
Cancelled and Returned are final. The request carries the status the merchant saw (`from`); if someone changed the
order meanwhile the API answers **409** and the page reloads it. Every move is written to the history with its author
and in the audit log, in one transaction.

## 6. Stock and payment (D30)

- **Confirmation**: one `Out` stock movement per line (reference = order number), once (`StockDeductedAt`). If a product
  no longer has enough stock, the confirmation is refused with the product's name.
- **Cancellation** after confirmation: the stock comes back (`In` movements, `StockRestoredAt`); a Pending order gives nothing back.
- **Return**: "Remettre en stock" (checked by default) gives the stock back; unchecked, it stays out (damaged items).
- Stock is never changed without a stock movement.
- **Payment** (cash on delivery): Delivered → `Paid`; returned after delivery → `Refunded`; Shipped → Returned (parcel
  refused) → `Failed`; Cancelled → `Failed`. An unpaid order is never marked as paid before delivery.

## 7. Notifications (D32)

Saved **in the same transaction** as the order event (outbox), then sent by a background service every 10 s
(`Notifications:DispatchIntervalSeconds`, batch of 50). A row is claimed before sending, so two senders never send it twice;
failures are retried after 1 min, 5 min, 15 min, 1 h (5 attempts), then marked failed. A unique key per event means
a replay never creates a second notification. **No email or SMS provider is connected**: messages are printed in the API
console (Development), as before; nothing is hardcoded.

## 8. Customers (D33)

Read: list, search, file with addresses and statistics, total spent = sum of **Delivered** orders. Manage: rename only
(email and phone are the login), block / unblock with a required reason (≤ 500 characters; a blocked customer cannot log in
or order, open sessions are refused), internal notes with author and date. All actions are audited.

## 9. Receipt and coupons

- **Bon de commande** (D31): shop, number and date, customer, delivery, lines, totals (with "Remise (CODE)"), "Paiement à
  la livraison" and its status. It is **not an invoice**: no invoice number, no legal mentions, **no VAT** (no tax rule was invented).
- **Coupons** (D35): percentage (0.01–100 %) or fixed amount (TND, at most the subtotal); optional first and last day
  (shop days, both included); optional maximum uses; active switch. One code per order, on the items' subtotal; free delivery
  compared **after** the discount. Checked again and counted **when the order is placed**, inside the checkout transaction and
  the shop's lock (the last use cannot be taken twice); a replayed checkout does not count twice. The use is **not** given back
  when the order is cancelled. A used coupon cannot be deleted.

## 10. Tests executed and their actual results

| Suite | Result | Run by |
|---|---|---|
| Backend (NUnit, PostgreSQL `tunishop_tests`) | After 5.2: **538 / 538 passed**. After 5.4: **562 / 562 passed**. After 5.6 (coupons, 29 new tests): you reported **"succeeded"**; the final total was not pasted (**591** expected) | you, 2026-12-18 / 19 |
| One failing run during the phase | 5.3: 1 failure (401 — a token issued after the test clock was moved); fixed by splitting the test, then passed | you |
| Frontend (Vitest): **209 tests** | **209 passed**; TypeScript (`tsc -b`), ESLint and production build OK | Claude, on a copy of the frontend, 2026-12-19 |
| Migrations | 4 migrations generated, read and applied ("succeeded") | you |

Final run to record here (paste the summary lines if you want the exact backend total in this report):
```powershell
# -E-commerce-backend (stop the API first)
dotnet test CleanArchitecture.slnx
# E-commerce_app
npm test; npm run lint
```
Cross-shop tests exist for orders, comments, receipts, customers, notes, notifications and coupons (another shop's
order / customer / coupon → 404; same coupon code allowed in two shops).

## 11. Known issues and limits

- **No email / SMS provider**: messages are queued and printed in the console (D32). WhatsApp (US-051) later.
- **Receipt ≠ invoice** (D31): a legal invoice needs numbering, tax ID and VAT rules from you first.
- **QuestPDF Community license** is free for companies under 1 M USD yearly revenue; check this before production.
- **Coupons**: no limit "once per customer", no minimum order amount, no coupon restricted to products or categories — not
  asked; can be added later. The customer's order page shows "Réduction" without the code (the merchant sees the code).
- **Pending orders** still hold stock with no expiry (D34) until confirmed or cancelled.
- **Contact-form inbox** (D16) postponed (D34); `messages.reply` exists but has no screen yet.
- Permissions stay in code (`RolePermissions`, D11), as you chose; custom roles would need a table later.
- Old reminders: remove `src/Web/appsettings.PostgreSQL.json` from git (an old password is inside — change that password);
  `Seed:AdminPassword` still holds the placeholder; run `npm install` once in `E-commerce_app` (a font package was added);
  commit both repositories.

## 12. Decisions that need your approval

1. **Coupons (D35)** as built: one code per order; use counted when the order is placed and **not given back** on
   cancellation; delete only if never used; days in the shop's time zone, both included; code unique per shop, in capitals. OK?
2. **Who manages coupons**: Owner and Administrator only (`coupons.manage`). OK, or also another role?
3. **Approve Phase 5** so that Phase 6 can start.

D29–D34 were approved during the phase and are recorded in CLAUDE.md.

## 13. Commands to start and test the application

```powershell
# 1 — Backend, in -E-commerce-backend
dotnet build CleanArchitecture.slnx
dotnet ef database update --project src/Infrastructure --startup-project src/Web   # adds only what is missing
dotnet test CleanArchitecture.slnx
dotnet run --project src/Web            # API: http://localhost:5000, docs: http://localhost:5000/scalar

# 2 — Frontend, in E-commerce_app (second window)
npm install
npm test
npm run lint
npm run dev          # dashboard: http://localhost:5173 — shops: http://<shop>.localhost:5173
```

## 14. Step-by-step: try Phase 5 on your computer

1. Start the API and the frontend (§13). Sign in to shop **fashion**'s dashboard.
2. **Coupons → Nouveau coupon**: `BIENVENUE`, Pourcentage, 10, no dates → "Actif".
3. On **http://fashion.localhost:5173**, as a customer: add products, **Commander**, type `bienvenue` in "Code promo" →
   "Réduction (BIENVENUE)" and the new total; confirm. The API console shows the email to the shop (`[DEV] E-MAIL NOT SENT`).
4. Dashboard: the bell shows **1**; **Commandes** lists the order "En attente". **Coupons**: BIENVENUE used **1** time,
   its delete button is off.
5. Use the ⋮ menu: **Passer à la confirmation** → stock decreases (**Stock** page, movement with the order number); the console
   shows the customer email and SMS.
6. Open the order: **Passer en préparation**, **Passer à l'expédition**, **Passer à la livraison** → payment "Payée".
   **Télécharger le bon de commande** → PDF with "Remise (BIENVENUE)".
7. Another order: confirm, then **Annuler la commande** → the stock comes back. Another: deliver it, then
   **Enregistrer un retour** with "Remettre en stock" unchecked → payment "Remboursée", stock unchanged.
8. **Clients**: open the customer → total spent = delivered orders only; add a note; **Bloquer** with a reason →
   the customer cannot log in on the shop any more; **Débloquer**.
9. Isolation: in shop **deco**'s dashboard none of this appears; the same code `BIENVENUE` can be created there separately.
