# BillingApp (Phase 1)

## Known Security Limitation
- **JWT storage in `localStorage`**: The Angular frontend currently stores the JWT session in `localStorage`. Any XSS vulnerability in the frontend could read the token. In a future hardening phase, consider switching to `HttpOnly`, `Secure`, `SameSite` cookies or a BFF pattern.

## Prerequisites
- .NET 10 SDK (`10.0.302` pinned via `global.json`)
- SQL Server LocalDB (`(localdb)\mssqllocaldb`)
- Node.js 22+ and Angular CLI 22+

## User-Secrets Setup
Run from the `BillingApp` root folder:

```powershell
dotnet user-secrets init --project src/BillingApp.Api
dotnet user-secrets set "Jwt:Key" "ReplaceWithAStrongKeyOfAtLeast32Characters!" --project src/BillingApp.Api
dotnet user-secrets set "Seed:Admin:Email" "admin@billing.local" --project src/BillingApp.Api
dotnet user-secrets set "Seed:Admin:Password" "Admin@12345!" --project src/BillingApp.Api
dotnet user-secrets set "Seed:BillingStaff:Email" "staff@billing.local" --project src/BillingApp.Api
dotnet user-secrets set "Seed:BillingStaff:Password" "Staff@12345!" --project src/BillingApp.Api
```

## Database Migration & Update
```powershell
dotnet dotnet-ef database update --project src/BillingApp.Infrastructure --startup-project src/BillingApp.Api
```

## Run
1. Start the API (`http://localhost:5080`):
   ```powershell
   dotnet run --project src/BillingApp.Api
   ```
2. Start the Angular UI (`http://localhost:4200`, proxying `/api` to `http://localhost:5080`):
   ```powershell
   cd billing-ui
   npm start
   ```
