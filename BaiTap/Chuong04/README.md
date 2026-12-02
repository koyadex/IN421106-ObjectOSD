# Chapter 4 Assignment — EduHub Database

REST API for club, event, registration, and attendance report management built with .NET 10, Clean Architecture, Entity Framework Core (PostgreSQL), Dapper, RFC 9457 `ProblemDetails`, and Serilog.

## Architecture

- `EduHub.Domain`: Entities (`Club`, `Event`, `Member`, `Registration`) and repository/Unit of Work abstractions (`IClubRepository`, `IEventRepository`, `IRegistrationRepository`, `IUnitOfWork`).
- `EduHub.Application`: Use-case services and handlers (`ClubService`, `EventService`, `GetEventsQueryHandler`, `RegisterForEventCommandHandler`, `GetEventRegistrationsQueryHandler`, `CancelRegistrationCommandHandler`), DTOs, `PagedResult<T>` / `PageRequest`, domain-level exceptions (`AppException`), and `IEventReportQuery`.
- `EduHub.Infrastructure`: `EduHubDbContext` (Fluent API mappings, `Init` migration, idempotent `SeedAsync`), EF Core repositories, `EfUnitOfWork`, and `DapperEventReportQuery` (parameterized raw SQL).
- `EduHub.API`: Controllers, request DTOs with DataAnnotations and `[FutureDate]`, `GlobalExceptionHandler` returning `ProblemDetails`, Serilog structured logging, Swagger UI, and DI/startup migration setup.
- `EduHub.Tests`: xUnit domain tests (`EventTests`) and Moq unit tests (`RegisterForEventTests`).

## Prerequisites and Setup

Requires `.NET 10 SDK`, `Docker` with `Docker Compose`, and `dotnet-ef` (`dotnet tool install --global dotnet-ef`).

All commands below assume the working directory is `BaiTap/Chuong04` (or pass the solution/project paths from the repository root).

### 1. Start PostgreSQL with Docker Compose

If host port `5432` is already occupied, configure a free port in `.env` (gitignored) and point `ConnectionStrings:DefaultConnection` to that port via User Secrets:

```bash
cat <<'EOF' > .env
DB_PORT=5435
DB_PASSWORD=secret
EOF

dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5435;Database=eduhub;Username=postgres;Password=secret" \
  --project EduHub.API

docker compose up -d
```

### 2. Build, Test, and Run

```bash
dotnet build EduHub.sln
dotnet test EduHub.sln
dotnet run --project EduHub.API
```

In `Development`, startup automatically runs `Database.MigrateAsync()` and `SeedAsync()` (controlled by `Database:AutoMigrate`, defaulting to `true` in Development). Seeded data includes:

- **3 clubs:** `Tech Club`, `Media Club`, `English Club`
- **2 events:** `Hackathon nhỏ` (capacity `2` for testing full-capacity rules) and `Workshop .NET 10` (capacity `50`)
- **3 members:** `SV001`, `SV002`, `SV003`

Swagger UI is available at `http://localhost:5000/swagger` (note: `/` returns `404` because endpoints are mapped under `/api/...` and Swagger is served at `/swagger`).

## API Endpoints

| Resource | Method & Route | Responses |
|---|---|---|
| Clubs | `GET /api/clubs?search=&page=1&pageSize=10` | `200 OK` (`PagedResult<ClubDto>`) |
| Clubs | `GET /api/clubs/{id}` | `200 OK`, `404 Not Found` |
| Clubs | `POST /api/clubs` | `201 Created`, `400 Bad Request` |
| Clubs | `PUT /api/clubs/{id}` | `200 OK`, `400 Bad Request`, `404 Not Found` |
| Clubs | `DELETE /api/clubs/{id}` | `204 No Content`, `404 Not Found` |
| Events | `GET /api/events?clubId=&search=&page=1&pageSize=10` | `200 OK` (`PagedResult<EventDto>`) |
| Events | `GET /api/events/{id}` | `200 OK`, `404 Not Found` |
| Events | `POST /api/events` | `201 Created`, `400 Bad Request` |
| Events | `PUT /api/events/{id}` | `200 OK`, `400 Bad Request`, `404 Not Found` |
| Events | `DELETE /api/events/{id}` | `204 No Content`, `404 Not Found` |
| Registrations | `POST /api/events/{eventId}/registrations` | `201 Created`, `400 Bad Request` (event full), `404 Not Found`, `409 Conflict` |
| Registrations | `GET /api/events/{eventId}/registrations` | `200 OK`, `404 Not Found` |
| Registrations | `DELETE /api/events/{eventId}/registrations/{registrationId}` | `204 No Content`, `404 Not Found` |
| Reports | `GET /api/reports/events?minRegistered=0` | `200 OK` (`IReadOnlyList<EventReportRow>`) |

Unhandled exceptions are mapped by `GlobalExceptionHandler` to RFC 9457 `ProblemDetails` (`400`, `404`, `409`, `500`) with a `traceId` extension, hiding internal exception messages for `500` responses outside `Development`.

## Design Notes

### 1. Why does this project define `IEventRepository` instead of `IMemberRepository` or a generic `IRepository<T>`?

- **No `IMemberRepository`:** In Chapter 4, `Member` has no dedicated CRUD or standalone search endpoints. The only member queries needed by the application are checking member existence during registration (`MemberExistsAsync`) and joining member details when listing event registrations (`GetByEventAsync`), both of which fit naturally on `IRegistrationRepository`. Adding `IMemberRepository` now would introduce unused methods and boilerplate.
- **No generic `IRepository<T>`:** Following the Interface Segregation Principle (ISP), each aggregate defines only the query contracts its use cases require (`IClubRepository.SearchAsync` filters by `search`, whereas `IEventRepository.SearchAsync` filters by `clubId` and `search` and orders by `StartTime`). A generic repository either forces unrelated entities behind identical CRUD signatures or leaks `IQueryable<T>` into `Application`, coupling application logic to EF Core.

### 2. Is `IUnitOfWork` necessary when `DbContext` is already a Unit of Work?

- **One reason to keep `IUnitOfWork`:** It preserves Clean Architecture's Dependency Rule by ensuring `EduHub.Application` does not reference `Microsoft.EntityFrameworkCore` or `EduHubDbContext`, while letting handlers explicitly commit once per use case (`SaveChangesAsync`) and making commit behavior easy to verify in Moq unit tests (`Mock<IUnitOfWork>`).
- **One reason to remove `IUnitOfWork`:** EF Core's `DbContext` (together with `DbSet<T>`) already implements the Unit of Work and Repository patterns out of the box. Wrapping `SaveChangesAsync` in a thin `EfUnitOfWork` adds an extra abstraction layer that can be unnecessary if the team does not plan to swap ORMs and tests persistence through integration tests against a database.
