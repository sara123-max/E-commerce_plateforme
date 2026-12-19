# Catalogue (Phase 3)

Categories, products, variants, product images and stock, for the merchant back-office.
Scope and rules: CLAUDE.md **D20** (catalogue rules) and **D21** (first variant takes over the stock).
Stories: US-014 to US-019, US-017 (alerts), US-035 (history). Brands (US-085) are postponed (D20).

## 1. Architecture

Same layers as the rest of the API (Clean Architecture, MediatR, FluentValidation, minimal API endpoint groups).

| Layer | Where | What |
|---|---|---|
| Domain | `src/Domain/Entities/` `Category`, `Product`, `ProductVariant`, `ProductImage`, `StockMovement`; `Constants/CatalogueRules.cs`; `Enums/StockLevel.cs` | Business rules that never depend on the database: SKU format, prices (promo ≤ price), category tree validity, variant options, a movement can never leave a negative stock |
| Application | `src/Application/Features/Catalogue/` `Categories/`, `Products/`, `Variants/`, `Images/`, `Stock/` | One command or query per action, its validator (French messages per field) and its handler. `StockLedger` is the only code that changes a stock |
| Infrastructure | `Data/Configurations/Tenant/*Configuration.cs`, `Media/LocalFileStorage.cs`, `Media/SkiaImageProcessor.cs` | Tables, keys and constraints; file storage; image resizing |
| Web | `src/Web/Endpoints/` `Categories.cs`, `Products.cs` (products + variants), `ProductImages.cs`, `Stock.cs`; `Infrastructure/MediaFiles.cs` | Thin endpoints: read the request, send the command, return the result |
| Frontend | `E-commerce_app/src/features/catalogue/` `categories/`, `products/`, `stock/` | Pages, dialogs, API calls with TanStack Query, forms with React Hook Form + Zod |

Every catalogue entity is **tenant-owned** (`BaseTenantEntity`): the shop comes from the server-side tenant
context, never from the request (see `multi-tenancy.md`). Links between catalogue rows use **composite
foreign keys** `(XId, StoreId) → (Id, StoreId)`, so the database itself refuses a product of shop A in a
category of shop B. A row of another shop is invisible (query filter) and answers **404**, exactly like a
row that does not exist.

## 2. API endpoints

All under `/api/v1`, JSON, errors as ProblemDetails (field errors in `errors`, business refusals in `detail`).
Lists are paginated: `page` (from 1), `pageSize` (default 20, max 100) → `{ items, page, pageSize, total, totalPages }`.

| Method & path | Permission | Purpose |
|---|---|---|
| `GET /categories` | products.read | Every category of the shop, flat list with `parentId`, `productCount`, `childCount` |
| `GET /categories/{id}` | products.read | One category with its parent and children |
| `POST /categories` | categories.write | Create `{ name, parentId }` |
| `PUT /categories/{id}` | categories.write | Rename / move `{ name, parentId }` |
| `DELETE /categories/{id}` | categories.write | Refused while it has sub-categories or products |
| `GET /products` | products.read | List; filters `search` (name, product or variant SKU), `categoryId` (with sub-categories), `status` (Active, Inactive), `stock` (InStock, Low, OutOfStock); `sort` (Newest, Name, PriceAsc, PriceDesc, StockAsc). Each item has `thumbnailUrl` |
| `GET /products/{id}` | products.read | Details with `variants` and `images`. `costPrice` is null for roles without products.write |
| `POST /products` | products.write | Create (with `initialStock`); refused at the plan's product limit |
| `PUT /products/{id}` | products.write | Update (no stock field: see §5) |
| `DELETE /products/{id}` | products.write | Deletes the product, its variants, images (rows **and files**) and stock history |
| `GET /products/{productId}/variants` | products.read | Variants of a product |
| `POST /products/{productId}/variants` | products.write | `{ size, color, material, sku, price, initialStock }` — at least one option; the first variant takes over the product's stock (D21) |
| `PUT /products/{productId}/variants/{variantId}` | products.write | Options, SKU, price (no stock) |
| `DELETE /products/{productId}/variants/{variantId}` | products.write | Refused while the variant has stock |
| `GET /products/{productId}/images` | products.read | Gallery, in order |
| `POST /products/{productId}/images` | products.write | `multipart/form-data`, one field `file` |
| `PUT /products/{productId}/images/{imageId}/primary` | products.write | Main image |
| `PUT /products/{productId}/images/order` | products.write | `{ imageIds: [...] }` — every image of the product, once |
| `DELETE /products/{productId}/images/{imageId}` | products.write | The next image becomes primary if needed |
| `GET /products/{productId}/stock-movements` | products.read | History, newest first; filters `variantId`, `type` |
| `POST /products/{productId}/stock-movements` | inventory.manage | `{ type, quantity, variantId, reason, reference }` |
| `GET /stock/alerts` | products.read | Products and variants at or below their threshold; filter `level` (Low, OutOfStock) |
| `GET /stock/summary` | products.read | `{ lowCount, outOfStockCount }` (sidebar badge) |
| `GET /media/{key}` | public | The image files themselves (static files, see §4) |

The full, always up-to-date list with request and response schemas is in Scalar: `http://localhost:5000/scalar` (Development).

## 3. Permissions

Defined in code (`Domain/Constants/Permissions.cs`, `RolePermissions.cs`, D11), checked on every endpoint with
`.RequirePermission(...)` against the member's role **loaded from the database for the current shop**.

| Role | products.read | products.write | categories.write | inventory.manage |
|---|---|---|---|---|
| Propriétaire (Owner) | ✓ | ✓ | ✓ | ✓ |
| Administrateur | ✓ | ✓ | ✓ | ✓ |
| Gestionnaire produits | ✓ | ✓ | ✓ | ✓ |
| Gestionnaire commandes | ✓ | — | — | — |
| Service client | ✓ | — | — | — |

The cost price is also filtered by permission inside the product query (D20), not only hidden in the UI.
The frontend hides the buttons a role cannot use (`useCan`), only for comfort.

## 4. Image storage

- **Checks** (`UploadProductImageCommand`): the file must be present, ≤ 5 MB, and its **first bytes** must be
  a JPG or PNG signature (`ImageSignature`) — the file name and the browser's Content-Type are not trusted.
  Then SkiaSharp must decode it, and its decoded size must be ≤ 40 megapixels (`CatalogueRules.MaxImagePixels`,
  protection against "image bombs"). At most 10 images per product.
- **Processing** (`SkiaImageProcessor`, SkiaSharp 4.159.0): phone photos are turned the right way up (EXIF
  orientation), reduced to fit in 1600 px and a 400 px thumbnail is made; JPG re-encoded at quality 85, PNG
  kept as PNG. Re-encoding removes every metadata (GPS position, camera…).
- **Storage** (`IFileStorage` → `LocalFileStorage`): files in a folder, keys built by the server only:
  `stores/{storeId}/products/{productId}/{random}.jpg` and `…_thumb.jpg`. The database keeps the keys and
  metadata (`ProductImages`), never the image bytes.
- **Serving**: `/media/{key}` (static files, `Cache-Control: immutable`, `nosniff`). Product images are public
  by nature (the shop shows them); the random names make them impossible to guess.
- **Deletion**: deleting an image or a product removes its files after the database change succeeded. If a
  file cannot be deleted, the error is logged and the shop is not affected.

Configuration (`appsettings.json`, section `Storage`):

| Setting | Default | Meaning |
|---|---|---|
| `Storage:Local:RootPath` | `media` | Folder of the files. Relative = inside `src/Web` (ignored by git: `src/Web/media/`) |
| `Storage:PublicBaseUrl` | empty | Empty: addresses are `/media/…` on the API (the frontend adds the API's origin). Set it to a CDN address in production |

To move to a cloud storage later (S3, Azure Blob…): write another `IFileStorage` and register it instead of
`LocalFileStorage` in `Infrastructure/DependencyInjection.cs`. Nothing else changes. With several API servers,
the local folder is **not** enough (each server would have its own files).

## 5. Stock rules

1. **The stock only changes through stock movements** (`StockMovements` table, never edited afterwards).
   A product's initial stock is its first movement ("Stock initial").
2. **Types:** `In` (entry, quantity > 0), `Out` (exit, quantity > 0 sent, stored negative, reason required),
   `Adjustment` (stock count: the counted stock is sent, the difference is stored, reason required).
3. **Never negative:** the change is one conditional SQL update (`stock + n >= 0`). Two exits at the same
   moment cannot both pass: one is refused with "Stock insuffisant : il reste N unité(s)." and leaves no trace.
4. **Variants:** a product with variants has its stock **per variant**; the product's stock is the sum,
   updated in the same transaction. A movement on such a product must name the variant.
5. **First variant (D21, Shopify way):** when the first variant is added to a product that already has stock,
   that variant takes the stock over; one `Adjustment` line "Stock du produit attribué à sa première variante"
   records it. If the stock changed meanwhile, everything is cancelled ("Réessayez").
6. A variant can only be deleted with 0 stock; a product deletion removes its history (no orders yet).
7. **Alerts:** level `Low` when stock ≤ the product's `lowStockThreshold` (default 5), `OutOfStock` at 0.
   Variants use their product's threshold.
8. **Reuse by Orders (Phase 5):** `StockLedger.ApplyAsync(StockChange)` is the single entry point; a sale
   will be an `Out` with the order number as `Reference`, a cancellation an `In`.

Every movement records who made it (`CreatedBy`, audit column) and when (`Created`).

## 6. Database

Migration **`20261217185934_AddCatalogue`** — creates 5 tables, changes nothing existing:

| Table | Key rules |
|---|---|
| `Categories` | Parent = `(ParentId, StoreId) → Categories(Id, StoreId)`, `RESTRICT`; index (StoreId, ParentId). Depth ≤ 5 and no cycle (checked in the domain); sibling names unique, case ignored (checked in the application) |
| `Products` | (StoreId, Sku) **unique**; category `(CategoryId, StoreId)`, `RESTRICT`; checks: Price > 0, 0 < PromoPrice ≤ Price, CostPrice ≥ 0, StockQuantity ≥ 0, LowStockThreshold ≥ 0; indexes (StoreId, CategoryId), (StoreId, Status) |
| `ProductVariants` | (StoreId, Sku) **unique**; product `(ProductId, StoreId)`, `CASCADE`; checks: Price > 0 or null, StockQuantity ≥ 0. A SKU is also unique across products and variants (checked in the application) |
| `ProductImages` | product `(ProductId, StoreId)`, `CASCADE`; **one primary image per product** (filtered unique index `IX_ProductImages_ProductId_Primary`) |
| `StockMovements` | product `(ProductId, StoreId)`, `CASCADE`; variant `SET NULL` (the label is kept); checks: Quantity ≠ 0, StockAfter ≥ 0; indexes (ProductId, Created), (StoreId, Created) |

Money columns are `numeric(18,3)` (D14), enums are stored as text. The later Phase 3 changes (images,
stock movements, first-variant take-over) needed **no other migration**.

## 7. Tests

| Area | Backend tests | Frontend tests |
|---|---|---|
| Categories | `CategoriesApiTests` (tree, cycles, depth, duplicates, delete rules, roles, other shop), `CatalogueTests` (domain) | `categories.test.tsx`, `category-tree.test.ts` |
| Products | `ProductsApiTests` (SKU, prices, pagination, search and filters, update never changes the stock, cost price per role, product limit, other shop) | `products.test.tsx`, `money.test.ts`, `page-items.test.ts` |
| Variants | `VariantsApiTests` (options, SKU, stock sum, take-over, delete rule, other shop) | `product-media.test.tsx` |
| Images | `ProductImagesApiTests` (resize, thumbnail, formats, damaged and oversized files, 10-image limit, primary, order, file deletion, roles, other shop), `SkiaImageProcessorTests`, `ImageSignatureTests` | `product-media.test.tsx` |
| Stock | `StockApiTests` (entries, exits, counts, never negative, two simultaneous exits, history, alerts, roles, other shop) | `stock.test.tsx` |
| Model | `CatalogueModelTests` (keys, constraints) | — |
