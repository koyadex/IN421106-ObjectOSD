# Chapter 6 Assignment — Testing, Docker, and CI/CD

![CI](https://github.com/koyadex/IN421106-ObjectOSD/actions/workflows/ci.yml/badge.svg)

Production-ready packaging of the EduHub API (.NET 10, Clean Architecture, JWT + Argon2id + Identity + QR check-in) with automated unit/integration tests, code coverage, a multi-stage Alpine Docker image, Docker Compose healthchecks, and a GitHub Actions CI/CD pipeline publishing to GitHub Container Registry (GHCR).

## Implemented Tasks

- **Unit tests (`EduHub.Tests/`)**:
  - `Clubs/CreateClubCommandTests.cs`: validates club creation and rejects empty/whitespace names with `ValidationException`.
  - `Events/CreateEventCommandTests.cs`: validates event creation, negative capacity rejection, and missing club `KeyNotFoundException`.
  - `Events/CheckInTests.cs`: verifies `CheckIn.Verify` sets `IsVerified` and `CheckedInAt` on first use and throws `InvalidOperationException` on duplicate verification.
  - `Registrations/RegisterForEventTests.cs`: verifies registration creation when open, full-event rejection, and duplicate registration rejection.
  - Existing `Auth/` and `CheckIns/` test suites remain untouched and passing.
- **Integration tests (`EduHub.Tests/Integration/ClubsApiTests.cs`)**:
  - Verifies `GET /api/clubs` (`401` without token, `200` with Member token), `POST /api/clubs` (`403` as Member, `201` as Admin with created club JSON), and `GET /api/clubs/{id}` (`404` for unknown ID) against `WebApplicationFactory<Program>` using EF Core InMemory.
- **Multi-stage Dockerfile (`EduHub.API/Dockerfile`)**:
  - Build stage on `mcr.microsoft.com/dotnet/sdk:10.0-alpine` with `.csproj`-first restore caching.
  - Runtime stage on `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` running as non-root `$APP_UID` on port `8080`, using BusyBox `wget` for container healthchecks to stay under 200 MB.
- **Docker Compose (`docker-compose.yml`)**:
  - Loads required `DB_PASSWORD` and `JwtSettings__Secret` values from `.env` (no hardcoded passwords).
  - Supports overriding the host PostgreSQL port via `DB_PORT` (defaults to `5432`).
  - Configures `pg_isready` healthcheck on `postgres`, `service_healthy` dependency on `api`, and `/healthz` healthcheck on `api`.
- **GitHub Actions CI/CD (`.github/workflows/ci.yml` at repository root)**:
  - `build-test` job restores, builds (`Release`), runs tests with Cobertura coverage, and uploads the coverage XML artifact on pushes and pull requests to `main`.
  - `push-image` job runs only after `build-test` succeeds on pushes to `main` and publishes `ghcr.io/<owner>/eduhub-api:latest` and `ghcr.io/<owner>/eduhub-api:<sha>`.

## Build, Test, and Coverage

Run commands from `BaiTap/Chuong06`:

```bash
dotnet build EduHub.sln -c Release
dotnet test EduHub.sln -c Release --collect:"XPlat Code Coverage" --results-directory ./coverage
```

Optional HTML coverage report:

```bash
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"./coverage/**/coverage.cobertura.xml" -targetdir:"./coverage/html" -reporttypes:Html
```

## Docker Build and Compose

Copy `.env.example` to `.env` (never commit `.env`) and set a strong `DB_PASSWORD` and a `JwtSettings__Secret` of at least 32 UTF-8 bytes. If host port `5432` is already in use, also set `DB_PORT=5436` (or another free port).

```bash
cp .env.example .env
# Edit .env with local values

docker build -f EduHub.API/Dockerfile -t eduhub-api .
docker compose up -d --build
curl -sf http://localhost:8080/healthz
```

Stop containers and remove the local volume when done:

```bash
docker compose down -v
```

## Pulling and Running from GHCR

After the `push-image` workflow runs on `main`:

```bash
docker pull ghcr.io/koyadex/eduhub-api:latest
docker run --rm -p 8080:8080 \
  -e JwtSettings__Secret="<at-least-32-byte-secret>" \
  ghcr.io/koyadex/eduhub-api:latest
```

Without `ConnectionStrings__DefaultConnection`, the API falls back to EF Core InMemory for quick verification. To connect to PostgreSQL, pass `-e ConnectionStrings__DefaultConnection="Host=<host>;Database=eduhub;Username=postgres;Password=<password>"`.
