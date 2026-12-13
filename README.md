# SalesCRM

A modern, secure, and scalable **Sales CRM** built with **ASP.NET Core Web API (.NET 10)**, **Entity Framework Core**, **Microsoft SQL Server**, **ASP.NET Core Identity + JWT**, **Swagger/OpenAPI**, and a **HTML5 / CSS3 / JavaScript / Bootstrap 5** frontend hosted inside `SalesCRM.API/wwwroot` for the initial version.

> **Project Status:** Initial project scaffolding only. Domain entities, authentication, business logic, database migrations, and UI pages are planned for subsequent implementation phases.

---

## Technology Stack

- **Backend:** ASP.NET Core Web API (`.NET 10`, `net10.0`)
- **Language:** C#
- **Database:** Microsoft SQL Server
- **ORM:** Entity Framework Core (`10.x`)
- **Authentication & Authorization:** ASP.NET Core Identity + JWT Bearer (with refresh-token rotation & revocation)
- **API Documentation:** Swagger / OpenAPI
- **Frontend:** HTML, CSS, JavaScript, Bootstrap (served from `src/SalesCRM.API/wwwroot`)
- **Testing:** xUnit (`SalesCRM.UnitTests`, `SalesCRM.IntegrationTests`)
- **Version Control:** Git & GitHub

---

## Roles & Access Model

1. **`SuperAdmin`** — Full system governance, administrative user/role management, audit log oversight, and full operational control.
2. **`Manager`** — Operational management across agents, lead assignment, pipeline oversight, customer management, and sales reporting.
3. **`SalesAgent`** — Multiple sales executive accounts with strict server-side row-level data isolation enforced via `AssignedAgentId`.

Initial admin provisioning (`SuperAdmin` and `Manager` — two initial admin accounts) will be handled through a secure configuration-based seeding process (via `dotnet user-secrets` / environment variables), never hardcoded credentials.

---

## Solution Structure

```text
SalesCRM/
├── global.json                        # Pins .NET SDK 10.0.404
├── .gitignore
├── README.md
├── SalesCRM.sln
├── docs/
│   ├── architecture.md                # Clean Architecture, RBAC, data model & security plan
│   └── api-conventions.md             # REST, status codes, pagination & Swagger conventions
├── src/
│   ├── SalesCRM.Domain/               # Core entities, enums, constants, exceptions (zero Infra/API deps)
│   ├── SalesCRM.Application/          # Use cases/services, DTOs, validators, abstractions
│   ├── SalesCRM.Infrastructure/       # EF Core, SQL Server, Identity, JWT, AuditLogs, Seeding
│   └── SalesCRM.API/                  # Controllers, middleware, Swagger, DI, wwwroot frontend
└── tests/
    ├── SalesCRM.UnitTests/            # Domain & Application unit tests
    └── SalesCRM.IntegrationTests/     # End-to-end API & authorization integration tests
```

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.404` pinned in `global.json`)
- Microsoft SQL Server (e.g., local `SQLEXPRESS` or SQL Server Developer/Enterprise)
- `dotnet-ef` CLI tool (`10.x`) for upcoming EF Core migrations

---

## Build & Test Commands

```powershell
dotnet restore
dotnet build
dotnet test
```

---

## Configuration & Secrets Policy

- **Never** commit passwords, JWT signing keys, API keys, or production connection strings to source control.
- Local development secrets will be stored using `dotnet user-secrets` on `src/SalesCRM.API` and environment variables in deployed environments.
