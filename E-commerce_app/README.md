# TuniShop — Frontend

React 19 + TypeScript + Vite + Tailwind CSS v4 + shadcn/ui.
One single app with several areas: public platform site, authentication, merchant dashboard,
platform Super Admin, and the shop storefront (resolved from the subdomain).

## Getting started

```powershell
npm install
npm run dev        # http://localhost:5173
```

The API URL comes from `VITE_API_BASE_URL` (see `.env.development`, defaults to
`http://localhost:5000/api/v1`). To override it locally, copy `.env.example` to `.env.local`.

## Scripts

| Command                | What it does                                  |
| ---------------------- | --------------------------------------------- |
| `npm run dev`          | Development server with hot reload            |
| `npm run build`        | Type-check (`tsc -b`) then production build   |
| `npm run lint`         | ESLint                                        |
| `npm run format`       | Format every file with Prettier               |
| `npm run format:check` | Check formatting without changing files       |
| `npm test`             | Run the tests once (Vitest + Testing Library) |
| `npm run test:watch`   | Run the tests in watch mode                   |

A Husky pre-commit hook runs ESLint and Prettier on staged files.

## Folder structure

```
src/
├─ app/                 App root: router, global providers, TanStack Query client
├─ assets/             Images imported by the code (e.g. auth illustration layers)
├─ components/
│  ├─ ui/               shadcn/ui primitives (generated — add with `npx shadcn add <name>`)
│  └─ shared/           Reusable composed components (TextField, PasswordField, CodeInput, ...)
├─ features/<module>/   One folder per business module
│  ├─ api/              API calls + TanStack Query hooks
│  ├─ components/       Module-specific components
│  ├─ pages/            Route pages
│  └─ schemas/          Zod schemas (form validation)
│  (catalogue/ is split by sub-module instead: categories/, products/, stock/ — each holds
│   its *-api.ts, pages, dialogs, form schema and tests side by side)
├─ hooks/              Shared React hooks (useCountdown, ...)
├─ layouts/             Page layouts per area (PlatformLayout, AuthLayout, DashboardLayout...)
├─ lib/                 api-client, env, utils
├─ test/                Test setup and render helpers
└─ types/               Shared TypeScript types (API errors...)
```

## Authentication (Phase 2)

| Route                                             | Page                                           | Access                  |
| ------------------------------------------------- | ---------------------------------------------- | ----------------------- |
| `/register`, `/register/verify`, `/register/shop` | Merchant sign-up in 3 steps                    | visitors only           |
| `/login`                                          | Login with e-mail or phone                     | visitors only           |
| `/forgot-password`                                | Asks for a reset link (e-mail) or code (SMS)   | visitors only           |
| `/reset-password`                                 | New password (link `?uid=&token=` or SMS code) | everyone                |
| `/dashboard`                                      | Merchant back-office (temporary home)          | signed in, with a shop  |
| `/dashboard/products`, `/categories`, `/stock`    | Catalogue (Phase 3, see below)                 | role with products.read |
| `/admin`                                          | Super Admin (temporary list of shops)          | Super Admin             |

How the session works (`src/features/auth/session/`):

- The **access token** (15 min) is kept **in memory only** — never in `localStorage`.
- The **refresh token** is an HttpOnly cookie set by the API; JavaScript cannot read it.
- After a page reload, the session is restored with one call to `/auth/refresh`.
- When an API call returns 401, `api-client` refreshes **once** and retries **once**.
  Only one refresh runs at a time, also across browser tabs (Web Locks API): the API rotates the
  refresh token and treats a reused one as theft.
- `RequireAuth` / `GuestOnly` (`features/auth/routes/guards.tsx`) only shape the UI; the API checks
  the session and the permissions on every request.

In development, the verification codes and reset links are printed in the **API console**
(`[DEV] E-MAIL NOT SENT`), see the backend `docs/authentication.md`.

## Catalogue (Phase 3)

Back-office layout (`layouts/DashboardLayout.tsx`, Figma "Admin" screens): white icon sidebar that can be reduced,
top bar with the shop and the user, side panel on phones. Menu entries come from `layouts/dashboard-nav.ts` and are
hidden when the role lacks the permission (`useCan`, `lib/permissions.ts`); the API checks every request anyway.

| Route                     | Screen                                                                                 |
| ------------------------- | -------------------------------------------------------------------------------------- |
| `/dashboard/categories`   | Category tree: create, rename, move, delete                                            |
| `/dashboard/products`     | Product list: search, filters (category, status, stock), sort, pages — kept in the URL |
| `/dashboard/products/new` | New product (with its initial stock)                                                   |
| `/dashboard/products/:id` | Product page: details/edit, photos, variants, stock movements and history              |
| `/dashboard/stock`        | Stock alerts (low / out of stock) with a restock button                                |

- Money: `lib/money.ts` — amounts typed as `89,9` or `89.900`, shown as `89,900 DT` (3 decimals, D14).
- Images: the API returns `/media/…`; `lib/media.ts` adds the API's origin. Uploads go through `apiClient`
  with a `FormData` body (no JSON Content-Type).
- Read-only roles see the same pages without action buttons; the cost price is not even sent to them.

## Storefront (Phase 4)

The same app shows a **shop** when it is opened on a shop's address, e.g. **http://fashion.localhost:5173**
(`src/lib/shop-host.ts` → `features/storefront/router.tsx`); on `localhost:5173` it shows the platform and the
merchant dashboard. The storefront calls the API on the shop's address too (`VITE_STOREFRONT_API_URL`, see
`.env.example`).

| Route                                                                                          | Page                                 | Access                          |
| ---------------------------------------------------------------------------------------------- | ------------------------------------ | ------------------------------- |
| `/`, `/products`, `/products/:id`                                                              | Shop home, catalogue, product        | everyone                        |
| `/cart`                                                                                        | Cart (in the browser for visitors)   | everyone                        |
| `/login`, `/register`, `/forgot-password`                                                      | Customer account of this shop        | visitors only                   |
| `/checkout`, `/order-confirmed/:number`                                                        | Cash-on-delivery checkout, thank-you | customer                        |
| `/account/orders`, `/account/orders/:number`, `/account/addresses`, `/account/profile`         | Espace Client                        | customer                        |
| `/dashboard/delivery`, `/dashboard/delivery/new`, `/dashboard/delivery/:id` (platform address) | Delivery methods                     | merchant with `delivery.manage` |

- The customer session works like the merchant one (token in memory, HttpOnly refresh cookie
  `tunishop_customer_refresh` on the shop's address).
- A visitor's cart is kept in `localStorage` with **product, option and quantity only** — never a price; it moves into
  the account at login. Prices, stock and delivery fees always come from the API.
- How the backend side works: backend `docs/storefront.md`.

## Conventions

- **Server state** with TanStack Query; never copy API data into local state.
- **Forms** with React Hook Form + Zod (`zodResolver`), using `TextField` for accessible fields.
- **API calls** only through `src/lib/api-client.ts` (JSON, cookies, ProblemDetails → `ApiError`).
- Tailwind only — no new `.css` files (theme tokens live in `src/index.css`).
- UI text in **French**; code, identifiers and comments in **English**.
- No `any` unless justified in a comment.
