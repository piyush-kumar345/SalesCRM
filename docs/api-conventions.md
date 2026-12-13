# SalesCRM API Conventions

## Routing & Versioning
- All API routes will use lowercase kebab-case under `/api/v1/<resource>` (e.g., `/api/v1/auth/login`, `/api/v1/leads`, `/api/v1/follow-ups`).
- Health check endpoint will be exposed outside versioned business resources (e.g., `/health`).

## Standard Response & Error Format
- Successful responses return appropriate HTTP status codes (`200 OK`, `201 Created` with `Location`, `204 No Content`).
- List endpoints support standardized pagination, sorting, and filtering (`pageNumber`, `pageSize`, `search`, `sortBy`, `sortDirection`) returning a `PagedResult<T>` envelope.
- Error responses use RFC 7807 `ProblemDetails` via global exception-handling middleware (no stack traces leaked outside Development).

## Authentication & Authorization Headers
- Protected endpoints require `Authorization: Bearer <access_token>`.
- Swagger UI will expose Bearer JWT authentication in Development for authorized testing.

## Security & Audit Conventions
- Every mutating endpoint validates DTOs before reaching persistence.
- Security-sensitive operations (login, failed login, token refresh/revocation, role changes, agent activation/deactivation, lead reassignment, deal close, customer deletion/archival) emit entries to `AuditLogs`.
