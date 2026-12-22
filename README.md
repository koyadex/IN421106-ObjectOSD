# IN421106 — Object-Oriented Software Development (EduHub)

![CI](https://github.com/koyadex/IN421106-ObjectOSD/actions/workflows/ci.yml/badge.svg)

Coursework repository for **IN421106 — Object-Oriented Software Development**, incrementally building the **EduHub** student club, event, registration, and QR check-in platform in .NET 10.

## Chapter Progress

| Chapter | Topic | Location | Status |
|---|---|---|---|
| Ch01 | Domain Modeling & User Stories | [`BaiTap/Chuong01/`](BaiTap/Chuong01/) | Completed |
| Ch02 | SOLID Refactoring & Design Patterns | [`BaiTap/Chuong02/`](BaiTap/Chuong02/) | Completed |
| Ch03 | Clean Architecture API Skeleton | [`BaiTap/Chuong03/`](BaiTap/Chuong03/) | Completed |
| Ch04 | PostgreSQL, EF Core, Dapper & Observability | [`BaiTap/Chuong04/`](BaiTap/Chuong04/) | Completed |
| Ch05 | Authentication, Authorization & QR Check-In | `BaiTap/Chuong05/` | In progress |
| Ch06 | Testing, Docker & CI/CD | [`BaiTap/Chuong06/`](BaiTap/Chuong06/) | Completed |

## CI/CD Pipeline

The repository workflow lives at [`.github/workflows/ci.yml`](.github/workflows/ci.yml):

- **Pull requests & pushes to `main`**: restores, builds (`Release`), runs `EduHub.Tests` with XPlat Code Coverage for `BaiTap/Chuong06`, and uploads the Cobertura report artifact.
- **Pushes to `main` (after tests pass)**: builds `BaiTap/Chuong06/EduHub.API/Dockerfile` and pushes `ghcr.io/koyadex/eduhub-api:latest` and `:<sha>` to GitHub Container Registry.

See [`BaiTap/Chuong06/README.md`](BaiTap/Chuong06/README.md) for local build, test, coverage, Docker Compose, and GHCR usage commands.
