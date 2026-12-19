# Database schema (Phases 1–5)

PostgreSQL, created ONLY by EF Core migrations (`src/Infrastructure/Data/Migrations`).
Migrations, in order:
1. `20261217025524_InitialCreate` — Phase 1 (platform, Identity, members, customers).
2. `20261217151631_AddPendingRegistrations` — sign-up before the account exists (D18).
3. `20261217160629_AddPasswordResetCodes` — SMS password-reset codes (D17).
4. `20261217185934_AddCatalogue` — Phase 3 catalogue: categories, products, variants, images, stock movements (details: `catalogue.md` §6).
5. `20261218013940_AddCustomerRegistrations` — Phase 4: customer sign-up steps.
6. `20261218021611_AddCartAndDeliveryMethods` — Phase 4: delivery methods, carts.
7. `20261218023528_AddOrders` — Phase 4: orders, order lines, status history, payments (cash on delivery).
8. `20261218191528_AddDeliveryMethodDetails` — Phase 4 (D28): delivery type, carrier, free threshold, governorates, min/max days.
9. `20261218221338_AddOrderManagement` — Phase 5 (D29/D30): `Orders.StockDeductedAt` / `StockRestoredAt`, table `OrderComments`.
10. `20261218234037_AddCustomerManagement` — Phase 5 (D33): table `CustomerNotes`.
11. `20261219010259_AddNotifications` — Phase 5 (D32): table `Notifications` (in-app list + outbox of emails / SMS).
12. `20261219041219_AddCoupons` — Phase 5 (D35): table `Coupons`, `Orders.CouponCode`.

Conventions (applied globally in `ApplicationDbContext.ConfigureConventions`):
- money: `numeric(18,3)` (TND has 1000 millimes, decision D14);
- enums: stored as readable text, max 32 characters (`'Active'`, `'Owner'`...);
- keys: `int` identity (D10), except ASP.NET Identity tables (`text` ids);
- audit columns on every business table: `Created`, `CreatedBy`, `LastModified`, `LastModifiedBy`.

## Tables

| Table | Kind | Purpose | Key rules |
|---|---|---|---|
| `Stores` | platform | One shop = one tenant (D1) | `Subdomain` unique |
| `Plans` | platform | Starter / Business / Enterprise (D7) | `Name` unique; prices ≥ 0 (check constraint) |
| `AuditLogs` | platform (StoreId nullable) | Who did what | indexed by (StoreId, Timestamp) |
| `RefreshTokens` | platform | Login sessions (Phase 2), hash only | `TokenHash` unique |
| `PendingRegistrations` | platform | Sign-up steps 1–2 (D18): contact, password hash, code hash, ticket hash | one open sign-up per email / phone |
| `PasswordResetCodes` | platform | SMS reset codes (D17), hash only | FK to the account (cascade); index (UserId, CreatedAt) |
| `AspNetUsers` + Identity tables | platform | Login accounts (staff, customers, Super Admin) | staff email/phone unique platform-wide (filtered on `Kind <> 'Customer'`) |
| `Subscriptions` | **tenant** | Trial → Pending → Active... (D2) | |
| `StoreMembers` | **tenant** | Staff account ↔ shop + role (D11) | (StoreId, UserId) unique; one `Owner` per shop (partial unique index) |
| `Customers` | **tenant** | Shop customer (D3, D13) | (StoreId, Email), (StoreId, Phone), (StoreId, UserId) unique |
| `CustomerAddresses` | **tenant** | Delivery addresses | FK (CustomerId, StoreId) → Customers(Id, StoreId); one default per customer |
| `Categories` | **tenant** | Category tree (US-014), ≤ 5 levels | parent FK (ParentId, StoreId), `RESTRICT` |
| `Products` | **tenant** | Products (US-015/016) | (StoreId, Sku) unique; price checks; stock ≥ 0 |
| `ProductVariants` | **tenant** | Size / colour / material (US-019) | (StoreId, Sku) unique; cascade with the product |
| `ProductImages` | **tenant** | Image keys and metadata (US-018) — the files are in the file storage | one primary image per product; cascade with the product |
| `StockMovements` | **tenant** | Stock history (US-017/035) | Quantity ≠ 0, StockAfter ≥ 0; cascade with the product; variant `SET NULL` |
| `CustomerRegistrations` | **tenant** | Customer sign-up steps (code hash, password hash) | one open sign-up per shop and email / phone |
| `DeliveryMethods` | **tenant** | Delivery options (US-073, D28): type, carrier, fee, free threshold, governorates (`text[]`), min/max days | (StoreId, Name) unique; fee ≥ 0; threshold > 0; 0 ≤ MinDays ≤ MaxDays |
| `Carts` / `CartItems` | **tenant** | Server cart of a customer (D26) | one cart per customer; one line per product + variant; 1–99 units |
| `Orders` | **tenant** | Orders (US-043..046), with a copy of customer, address, delivery and prices | (StoreId, Number) unique (from 1001); (StoreId, CustomerId, IdempotencyKey) unique; amounts ≥ 0 |
| `OrderItems` | **tenant** | Order lines (name, option, SKU, unit price copied) | product / variant `SET NULL` if deleted later |
| `OrderStatusHistory` | **tenant** | Every status of an order, with date and author | cascade with the order |
| `Payments` | **tenant** | One payment per order — cash on delivery only (D8) | cascade with the order |
| `OrderComments` | **tenant** | Internal comments on an order (US-023), author and date; never shown to the customer | FK (OrderId, StoreId) → Orders; cascade with the order |
| `CustomerNotes` | **tenant** | Internal notes on a customer (D33), author and date | FK (CustomerId, StoreId) → Customers; cascade with the customer |
| `Notifications` | **tenant** | In-app notifications of staff + emails / SMS waiting to be sent (outbox, D32): channel, status, attempts, next attempt | (StoreId, DedupeKey) unique, so a retry never creates a second one |
| `Coupons` | **tenant** | Promo codes (US-038/039, D35): type, value, first / last day, max uses, uses made, active | (StoreId, Code) unique; value > 0; 0 ≤ uses ≤ max; last day ≥ first day |

**tenant** = implements `ITenantOwned`: has `StoreId`, filtered and protected automatically (see `multi-tenancy.md`).

## Relationships

```mermaid
erDiagram
    Stores ||--o{ Subscriptions : has
    Plans  ||--o{ Subscriptions : "chosen in"
    Stores ||--o{ StoreMembers : employs
    AspNetUsers ||--o{ StoreMembers : "is member"
    Stores ||--o{ Customers : has
    AspNetUsers ||--o{ Customers : "logs in as"
    Customers ||--o{ CustomerAddresses : "delivers to"
    Stores ||--o{ CustomerAddresses : owns
    AspNetUsers ||--o{ RefreshTokens : has
    AspNetUsers ||--o{ PasswordResetCodes : has
    Stores |o--o{ AuditLogs : concerns
    Categories |o--o{ Categories : "parent of"
    Categories |o--o{ Products : contains
    Products ||--o{ ProductVariants : has
    Products ||--o{ ProductImages : shows
    Products ||--o{ StockMovements : "stock history"
    ProductVariants |o--o{ StockMovements : concerns
    Customers ||--o| Carts : has
    Carts ||--o{ CartItems : contains
    Customers ||--o{ Orders : places
    Orders ||--o{ OrderItems : contains
    Orders ||--o{ OrderStatusHistory : "status history"
    Orders ||--|| Payments : "paid by"
    Stores ||--o{ DeliveryMethods : offers
    Orders ||--o{ OrderComments : "internal comments"
    Customers ||--o{ CustomerNotes : "internal notes"
    Stores ||--o{ Notifications : sends
    Stores ||--o{ Coupons : offers
```

Deletes are `RESTRICT` everywhere except: a customer's addresses (cascade with the customer),
Identity child tables, refresh tokens and password-reset codes (cascade with the account), and a product's
variants, images and stock movements (cascade with the product).
Catalogue rows are linked with composite keys `(XId, StoreId)`, so two shops' rows can never be linked. Nothing tenant-owned is ever
deleted silently through another shop's row.

Phase 4: carts, cart lines, orders, order lines, status history and payments point to their customer / cart / order with
composite keys `(XId, StoreId)`, so they can never be linked across shops. Order lines point to the product and variant
with a simple key set to `NULL` if the product is deleted later — the line keeps its own copy of name, option, SKU and price.
Details: `storefront.md` §10.

Phase 5: order comments and customer notes use composite keys `(XId, StoreId)` too. An order keeps a copy of its coupon
code (`Orders.CouponCode`, text), not a link: the order stays readable if the coupon is changed later. A coupon already
used cannot be deleted (the API refuses; switch it off instead).

## Coming in later phases (D15)
Storefront content (homepage editor), brands (D20), subscriptions and platform analytics — each phase adds its own migration.
