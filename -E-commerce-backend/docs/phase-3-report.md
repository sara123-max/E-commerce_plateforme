# Phase 3 — Catalogue management: final report

Date: 2026-12-18. Scope: brief "PHASE 3 — CATALOGUE MANAGEMENT" (§1–§12).
How everything works: `docs/catalogue.md`. Decisions: CLAUDE.md **D20** (catalogue rules) and **D21** (first variant takes over the stock).
Status: **delivered, waiting for your approval.** Phase 4 has not been started.

## 1. Features implemented

| Area | Backend | Frontend |
|---|---|---|
| Categories (US-014) | Tree up to 5 levels; no cycle; sibling names unique (case ignored); deletion refused while it has sub-categories or products | `/dashboard/categories`: tree with counts, create / add sub-category / rename / move / delete |
| Brands | **Postponed** (D20, US-085 Could/R2): no entity, no endpoint, no screen | — |
| Products (US-015/016) | Create with initial stock, list with pages, search (name / product or variant SKU), filters (category with sub-categories, status, stock level), sort, details, update, delete. SKU unique per shop (products **and** variants). Prices `numeric(18,3)`, promo ≤ price, cost price shown only to roles that edit products. Plan / trial product limit | `/dashboard/products` (list, filters kept in the URL, pages) and `/dashboard/products/new`, `/dashboard/products/:id` (details + edit on one page, read-only for roles without products.write) |
| Variants (US-019) | Size / colour / material (at least one), own SKU, optional own price, own stock; product stock = sum; duplicate options refused; deletion only with 0 stock; **first variant takes over the existing stock** (D21) | "Variantes" section of the product page |
| Images (US-018) | JPG/PNG by content (magic bytes), 5 MB, ≤ 40 megapixels, 10 per product; resized to 1600 px + 400 px thumbnail with SkiaSharp, EXIF orientation applied, metadata removed; one primary image; order; files removed with the image or the product; `IFileStorage` abstraction with a local-folder implementation | "Photos" section: add (button or drag and drop), main photo, move, delete; thumbnail in the product list |
| Stock (US-017, US-035) | Entries, exits, stock counts, recorded as movements only; never negative (one conditional SQL update, safe with simultaneous requests); history with author; alerts and counts; `StockLedger` ready for Orders | "Mouvement de stock" dialog, "Historique du stock" on the product page, `/dashboard/stock` alerts page, red badge in the menu |
| Back-office layout | — | Figma "Admin" layout: icon sidebar (reducible), top bar, side panel on phones; menu by permission |

Every catalogue table is tenant-owned and linked with composite keys `(XId, StoreId)`; another shop's data answers 404.

## 2. Files created and modified

Backend (`-E-commerce-backend`) — **created**:
- Domain: `Entities/Category.cs`, `Product.cs`, `ProductVariant.cs`, `ProductImage.cs`, `StockMovement.cs`; `Constants/CatalogueRules.cs`; `Enums/StockLevel.cs`
- Application: `Common/Exceptions/ResourceNotFoundException.cs`; `Common/Models/PagedResult.cs`, `FieldErrors.cs`; `Common/Interfaces/IFileStorage.cs`, `IImageProcessor.cs`;
  `Features/Catalogue/Categories/` (`CategoryDtos`, `CategoryQueries`, `SaveCategory`, `DeleteCategory`),
  `Products/` (`ProductDtos`, `ProductQueries`, `ProductRules`, `SaveProduct`, `DeleteProduct`), `Variants/Variants.cs`,
  `Images/` (`ProductImages`, `ProductImageSupport`), `Stock/` (`StockLedger`, `StockMovements`, `StockAlerts`)
- Infrastructure: `Data/Configurations/Tenant/` (`Category`, `Product`, `ProductVariant`, `ProductImage`, `StockMovement` configurations); `Media/LocalFileStorage.cs`, `Media/SkiaImageProcessor.cs`; migration `Data/Migrations/20261217185934_AddCatalogue` (+ Designer, snapshot updated)
- Web: `Endpoints/Categories.cs`, `Products.cs`, `ProductImages.cs`, `Stock.cs`; `Infrastructure/MediaFiles.cs`
- Tests: `Domain.UnitTests/Entities/CatalogueTests.cs`; `Application.UnitTests/Common/Media/ImageSignatureTests.cs`;
  `Web.IntegrationTests/Isolation/` `CatalogueApiTestBase`, `CategoriesApiTests`, `ProductsApiTests`, `VariantsApiTests`, `ProductImagesApiTests`, `StockApiTests`;
  `Web.IntegrationTests/Persistence/CatalogueModelTests.cs`; `Web.IntegrationTests/Media/SkiaImageProcessorTests.cs`, `TestImages.cs`
- Docs: `docs/catalogue.md`, `docs/phase-3-report.md`

Backend — **modified**: `IApplicationDbContext.cs`, `ApplicationDbContext.cs` (catalogue tables), `Application/DependencyInjection.cs` (`StockLedger`),
`Infrastructure/DependencyInjection.cs` (storage, image processor), `Infrastructure.csproj` + `Directory.Packages.props` (SkiaSharp 4.159.0),
`UnhandledExceptionBehaviour.cs` (expected errors not logged as crashes), `ProblemDetailsExceptionHandler.cs` (404 in French),
`Web/Program.cs` (`/media`), `appsettings.json` (`Storage`), `.gitignore` (`src/Web/media/`), `PostgresApiFactory.cs` (temporary media folder for tests),
`docs/database.md`, `docs/getting-started.md`, `CLAUDE.md` (D20, D21, roadmap).

Frontend (`E-commerce_app/src`) — **created**:
- `features/catalogue/categories/` `categories-api.ts`, `category-tree.ts`, `CategoriesPage.tsx`, `CategoryFormDialog.tsx`, tests
- `features/catalogue/products/` `products-api.ts`, `variants-api.ts`, `images-api.ts`, `product-form.ts`, `product-labels.ts`, `ProductsPage.tsx`, `ProductFormPage.tsx`, `ProductPhotos.tsx`, `ProductVariants.tsx`, `VariantFormDialog.tsx`, tests
- `features/catalogue/stock/` `stock-api.ts`, `stock-labels.ts`, `StockMovementDialog.tsx`, `ProductStockHistory.tsx`, `StockPage.tsx`, tests
- `components/ui/dialog.tsx`; `components/shared/` `ConfirmDialog`, `PageHeader`, `Pagination`, `SelectField`, `StatusPill`, `TextAreaField`
- `layouts/dashboard-nav.ts`; `features/auth/session/use-can.ts`, `use-sign-out.ts`; `hooks/use-debounced-value.ts`; `lib/permissions.ts`, `media.ts`, `money.ts`, `page-items.ts` (+ tests)

Frontend — **modified**: `layouts/DashboardLayout.tsx` (Figma layout), `app/router.tsx`, `lib/api-client.ts` (file uploads) + test,
`types/api.ts` (`PagedResult`), `features/auth/components/SignOutButton.tsx`, `features/dashboard/pages/DashboardHomePage.tsx`, `README.md`.

## 3. API endpoints added

23 endpoints under `/api/v1` + the `/media` files — full table with permissions in `docs/catalogue.md` §2:
`/categories` (5), `/products` (5), `/products/{id}/variants` (4), `/products/{id}/images` (5), `/products/{id}/stock-movements` (2),
`/stock/alerts`, `/stock/summary`.

## 4. Database changes and migration

One migration: **`20261217185934_AddCatalogue`** — creates `Categories`, `Products`, `ProductVariants`, `ProductImages`,
`StockMovements` with tenant-scoped unique indexes (SKU per shop, one primary image per product), composite foreign keys and
check constraints (prices, no negative stock). Nothing existing was changed or deleted. Applied to `tunishop_dev` (the API
applies pending migrations at start in Development) and to `tunishop_tests` by the tests. The later changes (images, stock,
D21) needed no new migration. Details: `docs/catalogue.md` §6, `docs/database.md`.

## 5. Permissions implemented

Existing permissions from Phase 1 (D11) — none added: `products.read` (every role), `products.write`, `categories.write`,
`inventory.manage` (Owner, Administrateur, Gestionnaire produits). Matrix: `docs/catalogue.md` §3. The cost price is filtered
server-side by `products.write`. The Super Admin works in a shop only through the audited support access (D19).

## 6. Tests executed and their actual results

| Suite | Result | Run by |
|---|---|---|
| Frontend (Vitest): **16 files, 101 tests** | **101 passed**; TypeScript (`tsc -b`), ESLint and production build OK | Claude, on a copy of the frontend, 2026-12-18 |
| Backend (NUnit, PostgreSQL `tunishop_tests`) | **Passed** at each step: categories and products (364 passed, step 3.2); stock (step 3.3), images (step 3.4) and the D21 change: you reported "successful" each time — the final total was not pasted (about **397** expected) | you, 2026-12-17/18 |
| Manual, in the browser | categories, products, photos, variants, stock movements: "everything working" | you, 2026-12-18 |

Final run to record here (paste the summary lines):
```powershell
# -E-commerce-backend (stop the API first)
dotnet test CleanArchitecture.slnx
# E-commerce_app
npm test; npm run lint
```

Required test areas of the brief (§8): categories, products, variants, images, stock — each with the cross-shop test
("shop B cannot read or change shop A's data"). Brands: none (postponed).

## 7. Incomplete features and known issues

- **Brands** postponed (D20, approved).
- **Trying the roles from the interface** is not possible yet: there is no screen to invite a team member (US-010–012). The
  role behaviour is covered by API and frontend tests.
- **Image limit race:** two uploads sent at the very same moment on a product with 9 images could make it 11 (one more
  than the limit). Harmless; can be closed later with a database lock if needed.
- **Image addresses are public** (also for inactive products) — normal for shop images; names are random and unguessable.
- **Local image folder** only works with one API server: a cloud storage (or a shared volume) is needed before scaling.
- Product search uses a simple "contains" (no search index): fine for thousands of products; a PostgreSQL trigram index can
  be added if catalogues grow very large. Stock alerts are merged in memory for the same reason.
- Product deletion removes the stock history (no orders exist yet). From Phase 5, a product that was sold will be
  deactivated instead.
- Dashboard home is still the temporary welcome card (KPIs and charts come with statistics). The Figma search box and
  notification bell are not shown yet (nothing behind them yet).
- Reminders from Phase 2: remove `src/Web/appsettings.PostgreSQL.json` from git (old password inside);
  `Seed:AdminPassword` still holds the placeholder; commit both repositories.

## 8. Decisions that need your approval

1. **Product details and edit on one page** (brief §6 lists "Create", "Edit" and "Details" separately): roles that edit see
   the form; read-only roles see the same page greyed out with no buttons. OK, or do you want a separate read-only details page?
2. **Frontend folders**: `features/catalogue/` is split by sub-module (`categories/`, `products/`, `stock/`) instead of the
   `api/ components/ hooks/ pages/ schemas/` layout suggested in the brief — each sub-module keeps its API, pages, dialogs,
   schema and tests together. Keep it this way?
3. **Image storage for production**: one server with a persistent folder, or a cloud storage (S3, Azure Blob, …)? Needed
   before deployment, not before Phase 4.
4. **Approve Phase 3** so that Phase 4 (storefront, cart, checkout, customer accounts) can start.

D21 (first variant takes over the stock) was approved during the phase and is recorded in CLAUDE.md.

## 9. Commands to start and test the application

```powershell
# 1 — Backend, in -E-commerce-backend
dotnet build CleanArchitecture.slnx
dotnet test CleanArchitecture.slnx
dotnet run --project src/Web            # API: http://localhost:5000, docs: http://localhost:5000/scalar
#    (pending migrations, e.g. AddCatalogue, are applied at start in Development; or explicitly:)
dotnet ef database update --project src/Infrastructure --startup-project src/Web

# 2 — Frontend, in E-commerce_app (second window)
npm install          # first time only
npm test
npm run lint
npm run dev          # http://localhost:5173
```

Then: log in → **Catégories** (build a small tree) → **Produits** → *Nouveau produit* → on the product page add photos,
variants and a stock movement → **Stock** for the alerts.
