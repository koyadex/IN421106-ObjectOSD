# Chapter 5 — Authentication and Security (JWT + QR Check-in)

EduHub backend implementing password hashing with Argon2id, JWT access tokens, rotating refresh tokens with reuse detection, ASP.NET Core Identity with role/claim authorization policies, HMAC-SHA256 signed QR check-in tokens, restrictive CORS, HTTPS/HSTS enforcement, and rate limiting.

## Prerequisites

- .NET 10 SDK
- Docker & Docker Compose (for PostgreSQL 16)

## Setup & Run

1. Start PostgreSQL 16 (override `DB_PORT` if host port `5432` is occupied):

   ```bash
   cd BaiTap/Chuong05
   cp .env.example .env
   DB_PORT=5432 docker compose up -d postgres
   ```

2. Configure a strong JWT signing secret (>= 32 UTF-8 bytes) using user-secrets or environment variables (never commit real secrets):

   ```bash
   dotnet user-secrets set "JwtSettings:Secret" "$(openssl rand -base64 32)" --project EduHub.API
   ```

   Optional: set `QrSettings:Secret` (>= 32 UTF-8 bytes) to use a dedicated QR signing key; otherwise `QrTokenService` falls back to `JwtSettings:Secret`.

   If using a custom `DB_PORT`, pass the matching connection string:

   ```bash
   ConnectionStrings__DefaultConnection="Host=localhost;Port=5435;Database=eduhub;Username=postgres;Password=secret" \
     dotnet run --project EduHub.API
   ```

3. Open Swagger UI at `http://localhost:5050/swagger` (click **Authorize** and paste the JWT access token without the `Bearer ` prefix).

### Seeded Demo Accounts

Seeded automatically on startup when the database is empty (`DbSeeder.SeedAsync`):

| Email | Password | Role | Extra Claim |
|---|---|---|---|
| `admin@eduhub.local` | `Admin@123` | `Admin` | — |
| `member@eduhub.local` | `Member@123` | `Member` | — |
| `organizer@eduhub.local` | `Organizer@123` | `Member` | `permission = qr.issue` |

## API Endpoints

| Method | Route | Auth / Policy | Rate Limit | Description |
|---|---|---|---|---|
| `POST` | `/api/auth/register` | Anonymous | `auth` (10/min/IP) | Register a new `Member` account with Identity password validation |
| `POST` | `/api/auth/login` | Anonymous | `auth` (10/min/IP) | Authenticate and return `{ accessToken, refreshToken, expiresIn, tokenType }` |
| `POST` | `/api/auth/refresh` | Anonymous | `auth` (10/min/IP) | Rotate a valid refresh token; revokes entire session on reuse |
| `POST` | `/api/auth/logout` | Anonymous | — | Idempotently revoke a refresh token |
| `GET` | `/api/auth/me` | Authenticated | — | Return current token claims (`sub`, `email`, `role`, `permission`) |
| `GET` | `/api/clubs` | Authenticated | — | List clubs |
| `POST` | `/api/clubs` | `AdminOnly` | — | Create a club |
| `DELETE` | `/api/clubs/{id}` | `AdminOnly` | — | Delete a club |
| `GET` | `/api/events` | Authenticated | — | List events |
| `DELETE` | `/api/events/{id}` | `AdminOnly` | — | Delete an event |
| `POST` | `/api/events/{id}/register` | Authenticated | — | Register the current user for an event |
| `POST` | `/api/events/{id}/generate-qr` | `CanIssueQr` | — | Issue an HMAC-signed QR payload valid for 15 minutes |
| `POST` | `/api/events/{id}/checkin` | Authenticated | `checkin` (20/min/user) | Verify QR signature/expiry/event match, registration, and record check-in |

## Security Design Notes

- **Password hashing (`Argon2PasswordHasher` & `IdentityArgon2Hasher`)**: Uses Argon2id (`MemorySizeKb = 65536`, `Iterations = 4`, `Parallelism = 2`, `HashSize = 32`) with a 16-byte CSPRNG salt per hash stored as `base64(salt):base64(hash)`. Verification validates format and decoded byte lengths safely and compares digests with `CryptographicOperations.FixedTimeEquals`. Registered as the Identity `IPasswordHasher<AppUser>` after `AddIdentityCore<AppUser>`.
- **Authentication (`JwtTokenService`, `LoginCommandHandler`, `RefreshCommandHandler`)**:
  - Validates `JwtSettings:Secret` is at least 32 UTF-8 bytes and signs HMAC-SHA256 JWTs with `sub`, `email`, `jti`, `role`, and user claims.
  - `JwtBearer` sets `MapInboundClaims = false`, `ClockSkew = TimeSpan.Zero`, `NameClaimType = "sub"`, `RoleClaimType = "role"`, and validates issuer, audience, lifetime, and signing key.
  - Login normalizes emails (`Trim().ToLowerInvariant()`) and throws the exact same error message for missing accounts and invalid passwords to prevent user enumeration.
  - Refresh tokens are persisted solely as SHA-256 hashes. Every refresh rotates the token; presenting an already-revoked token revokes all active tokens for that user. Logout is idempotent.
- **Authorization (`Policies`)**:
  - `AdminOnly` requires the `Admin` role.
  - `CanIssueQr` allows either the `Admin` role or the `permission = qr.issue` claim.
  - Identity enforces unique emails and passwords with minimum length 8, uppercase, and digit rules.
- **Signed QR Check-in (`QrTokenService`, `CheckInService`)**:
  - Encodes `base64url(json{eventId, issuedAt}).base64url(HMAC-SHA256)` with a 15-minute TTL.
  - Validation splits strictly into 2 parts and verifies the HMAC signature using `CryptographicOperations.FixedTimeEquals` **before** parsing JSON or checking expiration, catching `FormatException`, `JsonException`, and `ArgumentOutOfRangeException` as `Invalid`.
  - Check-in verifies event existence, QR validity/expiry/event match, non-cancelled registration, and uniqueness before creating and verifying the `CheckIn` record.
- **Transport & Browser Security (`Program.cs`)**:
  - Restrictive CORS policy `EduHubWeb` reads origins from `Cors:AllowedOrigins` and permits only `GET`/`POST`/`DELETE` with `Authorization`/`Content-Type` headers, registered before `UseAuthentication`.
  - Enables `UseHsts()` and `UseHttpsRedirection()` outside `Development`.

## Build & Test

```bash
cd BaiTap/Chuong05
dotnet build EduHub.sln -c Release
dotnet test EduHub.sln -c Release
```
