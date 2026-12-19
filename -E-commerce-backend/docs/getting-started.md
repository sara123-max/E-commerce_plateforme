# TuniShop API — getting started (local development)

Run every command from the backend folder (`-E-commerce-backend`).

## 1. Prerequisites
- .NET SDK 10 (see `global.json`)
- PostgreSQL running locally (default port 5432)
- EF Core CLI: `dotnet tool install --global dotnet-ef`

## 2. Secrets (never in appsettings.json)
Secrets are stored outside the repository with .NET User Secrets
(on Windows: `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`).

```powershell
dotnet user-secrets set "ConnectionStrings:E-commerceDB" 'Host=localhost;Port=5432;Database=tunishop_dev;Username=postgres;Password=<your password>' --project src/Web
# Optional: default development Super Admin
dotnet user-secrets set "Seed:AdminEmail" "admin@tunishop.local" --project src/Web
dotnet user-secrets set "Seed:AdminPassword" "<a strong password>" --project src/Web
```

Do not paste the output of `dotnet user-secrets list` anywhere: it shows your passwords.

JWT signing key (required: the API refuses to start without it). Generate a random key and store it
without ever displaying it (Windows PowerShell):

```powershell
$bytes = New-Object byte[] 48
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project src/Web
```

In other environments use environment variables instead, e.g. `ConnectionStrings__E-commerceDB`, `Jwt__SigningKey`.

## 3. Database
Development database: `tunishop_dev` (created by the first `database update` if it does not exist).
The old template database `E-commerceDB` is no longer used and is never touched.

Migrations live in `src/Infrastructure/Data/Migrations`. The schema changes ONLY through migrations
(never `EnsureCreated` / `EnsureDeleted`, never by hand in pgAdmin).

```powershell
# After changing entities or configurations: create a migration, then READ it before applying
dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Web --output-dir Data/Migrations
# Apply pending migrations
dotnet ef database update --project src/Infrastructure --startup-project src/Web
# See which migrations are applied
dotnet ef migrations list --project src/Infrastructure --startup-project src/Web
```

When the API starts in Development it also applies pending migrations and seeds:
the `SuperAdmin` role, the 3 plans (Starter, Business, Enterprise — only if the table is empty)
and, if `Seed:AdminEmail` / `Seed:AdminPassword` are set, a Super Admin account.

## 4. Build, test, run
The PostgreSQL isolation tests need a dedicated TEST database (they empty its tables before each test;
they refuse to run on a database whose name does not end with `_tests`). Configure it once
(use single quotes in PowerShell, and never paste the line anywhere):

```powershell
dotnet user-secrets set "ConnectionStrings:TestDb" 'Host=localhost;Port=5432;Database=tunishop_tests;Username=postgres;Password=<your password>' --id tunishop-tests
```

Without it, those tests are reported as ignored (never as passed).

```powershell
dotnet build CleanArchitecture.slnx
dotnet test CleanArchitecture.slnx
dotnet run --project src/Web          # API docs: http://localhost:5000/scalar (Development only)
```

## 4b. Run the whole app (API + frontend)
1. API: `dotnet run --project src/Web` (http://localhost:5000).
2. Frontend, in `E-commerce_app`: `npm install` (first time) then `npm run dev` (http://localhost:5173).
3. Open http://localhost:5173/register and create a shop.

No email/SMS provider is connected yet: in Development the verification codes and password-reset links
are written in the **API console**, on lines starting with `[DEV] E-MAIL NOT SENT` / `[DEV] SMS NOT SENT`.
The reset link points to `App:FrontendBaseUrl` (`http://localhost:5173` in `appsettings.Development.json`).

## 4c. Product images (Phase 3)
Uploaded images are written to `src/Web/media/` (setting `Storage:Local:RootPath`, folder ignored by git) and
served by the API at `http://localhost:5000/media/...`. The tests use a temporary folder and delete it afterwards.
The first `dotnet build` downloads SkiaSharp (image resizing); it needs internet once. See `docs/catalogue.md` §4.

Stop the API (Ctrl+C) before `dotnet build` / `dotnet test`: on Windows a running API locks its own files and
the build fails with "being used by another process". `dotnet watch --project src/Web` restarts the API by itself
after code changes.

## 4d. Storefronts (Phase 4)
Each shop has its own address: `http://<subdomain>.localhost:5173` (e.g. `http://fashion.localhost:5173`); browsers
send every `*.localhost` name to your computer, no hosts-file change is needed. The storefront calls the API on the
shop's address too (`http://fashion.localhost:5000/api/v1`). The merchant dashboard stays on `http://localhost:5173`.
Customer sign-up codes are printed in the API console like the merchants' ones. Before customers can order, the shop
needs at least one delivery method (**Livraison** in the dashboard). Step-by-step test with two shops:
`docs/storefront.md` §11.

## 5. CORS
Allowed browser origins are configured in `Cors:AllowedOrigins`
(`src/Web/appsettings.Development.json` for local development: the Vite dev server
`http://localhost:5173` and shop subdomains `http://*.localhost:5173`).
No other origin can call the API from a browser.

## 6. Aspire AppHost
`src/AppHost` is kept but not used for now: it needs Docker/Podman. Run `src/Web` directly.

## 7. More documentation
- `docs/database.md` — tables, rules, relationships.
- `docs/multi-tenancy.md` — how shops are kept apart, and how to test it.
- `docs/authentication.md` — sign-up, login, tokens, password recovery, roles, audit log.
- `docs/phase-2-report.md` — what Phase 2 delivered, test and security results, open items.
- `docs/catalogue.md` — catalogue: endpoints, permissions, image storage, stock rules, tables.
- `docs/phase-3-report.md` — what Phase 3 delivered, test results, open items.
- `docs/storefront.md` — storefront, customer accounts, cart, checkout (cash on delivery), stock, delivery, Espace Client.
- `docs/phase-4-report.md` — what Phase 4 delivered, test results, open items.
