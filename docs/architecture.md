# SalesCRM Architecture & Design Specification

## 1. Architectural Style

SalesCRM follows a **4-layer Clean Architecture Modular Monolith** targeting **.NET 10 (`net10.0`)**:

```text
Frontend (HTML / CSS / JS / Bootstrap in SalesCRM.API/wwwroot)
        │  Same-origin HTTPS + JWT Bearer
        ▼
┌──────────────────────────────────────────────────────────┐
│ SalesCRM.API                                             │
│ Controllers, Middleware, Swagger/OpenAPI, DI, wwwroot    │
└───────────────────────────┬──────────────────────────────┘
                            ▼
┌──────────────────────────────────────────────────────────┐
│ SalesCRM.Application                                     │
│ Services / Use Cases, DTOs, Validators, Interfaces       │
└───────────────┬──────────────────────────┬───────────────┘
                ▼                          │
┌──────────────────────────────┐           │
│ SalesCRM.Domain              │◄──────────┘
│ Entities, Enums, Constants,  │
│ Domain Exceptions            │  (Independent of Infrastructure & API)
└───────────────▲──────────────┘
                │
┌───────────────┴──────────────────────────────────────────┐
│ SalesCRM.Infrastructure                                  │
│ EF Core 10, SQL Server, ASP.NET Core Identity, JWT,      │
│ Refresh Tokens, AuditLogs, Configuration Seeding         │
└──────────────────────────────────────────────────────────┘
```

### Dependency Rules
- `SalesCRM.Domain` has **no dependencies** on `SalesCRM.Application`, `SalesCRM.Infrastructure`, `SalesCRM.API`, Entity Framework Core, or ASP.NET Core.
- `SalesCRM.Application` references only `SalesCRM.Domain` and defines interfaces (`IAppDbContext`, `ICurrentUserService`, `IJwtTokenService`, `IAuditLogService`, etc.).
- `SalesCRM.Infrastructure` implements Application interfaces and references `SalesCRM.Application` and `SalesCRM.Domain`.
- `SalesCRM.API` is the composition root and references `SalesCRM.Application` and `SalesCRM.Infrastructure`.
- **CORS** is intentionally omitted for the initial version because the frontend lives in `SalesCRM.API/wwwroot` (same-origin). CORS will be configured only if/when a separate frontend origin is introduced.

---

## 2. Roles, Provisioning & Authorization

### Roles
| Role | Intended Scope |
| :--- | :--- |
| `SuperAdmin` | Full system governance, managing `Manager` and `SalesAgent` accounts, viewing `AuditLogs`, full access across all CRM modules. |
| `Manager` | Managing `SalesAgent` accounts, lead intake & assignment/reassignment, pipeline oversight, customer management, follow-up monitoring, and sales reports. |
| `SalesAgent` | Managing only assigned leads, pipeline deals, converted/assigned customers, personal follow-ups, personal dashboard metrics, and notifications. |

### Initial Admin Seeding
- Exactly **two initial admin accounts** (one `SuperAdmin` and one `Manager`) will be provisioned during startup via an idempotent configuration-based seeder.
- Credentials must **never** be hardcoded in source code or committed to `appsettings.json`. They will be supplied via `dotnet user-secrets` in development or environment variables / secret vault in deployment.
- Multiple `SalesAgent` accounts can be created and managed by authorized administrators after startup.

### Strict Agent-Level Data Isolation
- Business records owned by or assigned to an executive (`Lead`, `Deal`, `Customer`, `FollowUp`, `Notification`) carry `AssignedAgentId` (foreign key to `ApplicationUser.Id`).
- All `SalesAgent` queries and mutations must enforce server-side ownership checks (`record.AssignedAgentId == currentUser.UserId`) inside Application services and authorization policies — never relying solely on frontend filtering.

---

## 3. Authentication & Token Security Plan

- **Identity:** ASP.NET Core Identity (`ApplicationUser`, `IdentityRole<Guid>`) with strong password policies, normalized email/username uniqueness, and account lockout on repeated failed logins.
- **JWT Access Tokens:** Short-lived signed tokens carrying `sub` (UserId), `email`, `jti`, and `role` claims, validated with strict `Issuer`, `Audience`, `Lifetime`, and `IssuerSigningKey` checks (`ClockSkew` minimized).
- **Refresh-Token Rotation & Revocation:**
  - Refresh tokens are generated using a cryptographically secure RNG and stored **hashed** in SQL Server (`RefreshTokens` table) with `ExpiresAtUtc`, `CreatedByIp`, `ReplacedByTokenHash`, `RevokedAtUtc`, and `RevokedReason`.
  - Every refresh operation rotates the token (issues a new access + refresh token pair and revokes the previous refresh token).
  - Reuse of an already-revoked refresh token triggers family revocation (revoking active tokens for that user/session) and writes a security entry to `AuditLogs`.
  - Logout and password changes revoke active refresh tokens.

---

## 4. Planned Core Modules & Data Model

### Core Entities & Relationships
- **`ApplicationUser` (Identity) & `AgentProfile`:** One-to-one profile for `SalesAgent` metadata (employee code, territory, monthly target, active status, manager/admin references).
- **`Lead`:** Contact details, source, status, estimated value, `AssignedAgentId` (nullable until assigned, indexed FK to `ApplicationUser`), `AssignedByUserId`, timestamps.
- **`LeadAssignmentHistory`:** Tracks every assignment/reassignment (`LeadId`, `FromAgentId`, `ToAgentId`, `AssignedByUserId`, `AssignedAtUtc`, `Reason`).
- **`PipelineStage` & `Deal`:** Configurable ordered stages (`New`, `Contacted`, `Qualified`, `Proposal`, `Negotiation`, `Won`, `Lost`) with `Deal` linked to `Lead` / `Customer` and `AssignedAgentId`.
- **`DealStageHistory`:** Immutable stage transition history for funnel conversion and velocity reporting.
- **`Customer`:** Account/contact details, converted from a won `Lead` (optional FK `OriginLeadId`) or created directly, with `AssignedAgentId`.
- **`FollowUp`:** Scheduled calls, meetings, emails, or tasks linked to `Lead` / `Customer` / `Deal`, with `AssignedAgentId`, `DueAtUtc`, priority, status, and completion notes.
- **`Notification`:** Per-user notifications (`RecipientUserId`, type, title, message, reference entity type/id, `IsRead`, `CreatedAtUtc`).
- **`RefreshToken`:** Secure refresh token storage with rotation chain and revocation fields.
- **`AuditLog`:** Immutable record of security & business events (`ActorUserId`, `ActorRole`, `Action`, `EntityName`, `EntityId`, `OldValuesJson`, `NewValuesJson`, `IpAddress`, `CorrelationId`, `OccurredAtUtc`).

### Database Integrity Plan (SQL Server + EF Core)
- Explicit Fluent API `IEntityTypeConfiguration<T>` classes under `SalesCRM.Infrastructure/Persistence/Configurations`.
- Proper foreign keys with controlled delete behaviors (`Restrict` / `NoAction` on user/agent references to prevent accidental cascade data loss).
- Targeted indexes on `AssignedAgentId`, `Status`, `DueAtUtc`, `Email`, `OccurredAtUtc`, and composite dashboard/reporting filters.
- Check constraints / precision specifications (`decimal(18,2)` for monetary amounts, max lengths on all strings).

---

## 5. Implementation Roadmap (Pending Approval)

1. **Phase 1 — Domain & Persistence Foundation:** Core entities, enums, `AppDbContext`, Fluent API configurations, and initial EF Core migration.
2. **Phase 2 — Security & Seeding:** ASP.NET Core Identity, JWT + Refresh Token rotation, `SuperAdmin`/`Manager` config-based seeding, `AuditLogs`, Swagger Bearer auth.
3. **Phase 3 — Core CRM Modules:** Agent Management, Lead Management & Assignment, Sales Pipeline, Customer Management, Follow-ups, Notifications, Dashboards & Reports.
4. **Phase 4 — Frontend (`wwwroot`):** Login, Admin/Manager Dashboard, Agent Dashboard, module views with Bootstrap 5 and modular JS.
5. **Phase 5 — Verification:** Unit tests, integration tests (including RBAC & `AssignedAgentId` isolation tests), and end-to-end QA.
