# Architecture notes

## 1. Overview

```
┌────────────────────────┐   HTTPS + JWT   ┌───────────────────────────────┐   EF Core   ┌──────────────────┐
│ React SPA (Vite)       │ ──────────────▶ │ ASP.NET Core Web API (.NET 8) │ ──────────▶ │ Azure SQL / SQL  │
│ Azure Static Web Apps  │ ◀────────────── │ Azure App Service (F1)        │             │ Server (SQLite   │
└────────────────────────┘   JSON / RFC7807└───────────────────────────────┘             │ for local dev)   │
                                                     │ logs / telemetry                    └──────────────────┘
                                                     ▼
                                           App Service logs / Application Insights
```

## 2. Clean Architecture layers

Dependencies point **inwards only**:

```
API  ──▶ Application ──▶ Domain
 │            ▲
 └──▶ Infrastructure
```

| Project | Responsibility | Depends on |
|---|---|---|
| **Domain** | Entities (`Event`, `Booking`, `Notification`), enums, `Roles`, invariants (`DomainException`). No framework references. | – |
| **Application** | Use cases (`EventService`, `BookingService`, `ReportService`, `WaitlistPromoter`), DTOs, abstractions (`IUnitOfWork`, repositories, `INotificationService`, `IAuthService`, `IUserService`, `ICurrentUserService`, `IDateTimeProvider`), application exceptions. | Domain |
| **Infrastructure** | `AppDbContext` (Identity + entities), EF configurations, repositories, `UnitOfWork`, Identity/JWT (`AuthService`, `UserService`, `JwtTokenService`), `NotificationService`, reminder background job, DB seeding. | Application |
| **API** | Controllers, exception → ProblemDetails middleware, `CurrentUserService` (reads JWT claims), Swagger, CORS, health checks, composition root (`Program.cs`). | Application, Infrastructure |

`ApplicationUser` (Identity) lives in Infrastructure so the Domain stays framework-free; domain entities reference users by their string `Id`.

## 3. Domain model

```
ApplicationUser 1 ──── * Event        (OrganiserId)
ApplicationUser 1 ──── * Booking      (UserId)
Event           1 ──── * Booking      (EventId, cascade)
ApplicationUser 1 ──── * Notification (UserId)
```

**Event** – Title, Description, Category, StartDate, EndDate, Location, Capacity, `ConfirmedCount`, Status (`Draft | Published | Cancelled | Completed`), OrganiserId, ReminderSent, `ConcurrencyStamp`.

**Booking** – EventId, UserId, Status (`Confirmed | Waitlisted | Cancelled`), BookedAt, ConfirmedAt, WaitlistedAt, CancelledAt, Attended. Unique index on `(EventId, UserId)` → one row per participant per event; re-booking after cancelling re-activates the same row.

Business rules live on the entities (`Event.Publish`, `Event.TryReserveSeat`, `Booking.PromoteFromWaitlist`, …) so they are unit-testable without a database.

## 4. Booking consistency (no overbooking, no duplicates)

1. `BookingService.BookAsync` runs inside `IUnitOfWork.ExecuteInTransactionAsync` (DB transaction wrapped in the EF execution strategy, required for Azure SQL retry-on-failure).
2. It loads the event, rejects the request if the participant already has an active booking (409), then calls `Event.TryReserveSeat()`.
3. `TryReserveSeat` increments `ConfirmedCount` and generates a new `ConcurrencyStamp`. EF Core uses the stamp as an **optimistic concurrency token** (`WHERE ConcurrencyStamp = @original`).
4. If two requests race for the last seat, the second `SaveChanges` affects 0 rows → `DbUpdateConcurrencyException` → translated to `ConcurrencyConflictException`.
5. `ConcurrencyRetry` re-runs the whole operation (max 3 attempts) with fresh data — the loser now sees the event is full and is placed on the **waitlist**.
6. Two simultaneous duplicate requests from the same user are stopped by the unique `(EventId, UserId)` index and end up as a clean 409.

**Waitlist promotion** (`WaitlistPromoter`) fills every free seat, oldest `WaitlistedAt` first. It runs in the same transaction when a confirmed booking is cancelled and when an organiser increases capacity. Notifications are sent **after** the transaction commits.

## 5. Authentication & authorization

- ASP.NET Core Identity (`AddIdentityCore` + roles + EF stores) handles password hashing, lockout (5 attempts / 5 min) and password-reset tokens.
- `JwtTokenService` issues HMAC-SHA256 tokens with `sub`, `email`, `name`, and `role` claims (`MapInboundClaims = false`, `RoleClaimType = "role"`); lifetime from `Jwt:ExpiryMinutes`.
- **Endpoint level**: `[Authorize(Roles = ...)]` on controllers/actions.
- **Resource level**: `AccessGuard` in the Application layer – organisers can only manage *their* events, participants only cancel *their* bookings, SuperAdmin manages everything.
- Self-registration always creates a `Participant`; only the SuperAdmin can promote to `EventOrganiser`. The SuperAdmin account itself is seeded from configuration (`SeedAdmin__Email`, `SeedAdmin__Password`) and cannot be demoted or deactivated.

## 6. Error handling

`ExceptionHandlingMiddleware` maps exceptions to RFC 7807 ProblemDetails:

| Exception | HTTP |
|---|---|
| `RequestValidationException`, `DomainException` | 400 |
| `AuthenticationFailedException` | 401 |
| `ForbiddenAccessException` | 403 |
| `NotFoundException` | 404 |
| `ConflictException`, `ConcurrencyConflictException` | 409 |
| anything else | 500 (details only in Development) |

Model validation (DataAnnotations on request DTOs) is automatic via `[ApiController]`.

## 7. Notifications & background work

`NotificationService` writes each notification to the `Notifications` table (shown in the SPA's notification centre), logs it (visible in App Service logs / Application Insights) and sends e-mail when `Smtp:Enabled=true`. Failures are logged and never break the business operation.

`EventReminderBackgroundService` runs every `Reminders:IntervalMinutes` and sends reminders `Reminders:HoursBefore` hours before an event, then auto-completes events whose end date has passed. (On the F1 plan the app sleeps when idle, so the job runs while the app is awake – fine for the capstone; a WebJob/Azure Function would be the production choice.)

## 8. Key decisions

| Decision | Why |
|---|---|
| Seat counter + optimistic concurrency instead of `COUNT(*)` + serializable isolation | Works identically on SQL Server and SQLite, no lock escalation, and conflicts are rare and cheap to retry. |
| GUID keys generated in the domain | Entities are valid before they are saved; no DB round-trip needed for IDs. |
| Enums stored as strings | Readable data in the database and in reports. |
| SQLite for local dev, SQL Server migrations for prod | Anyone can clone and run with zero setup; production still uses proper migrations. |
| Notifications persisted in DB | Gives an audit trail and an in-app inbox without needing a paid e-mail service. |
| Static Web Apps for the SPA, App Service for the API | Both have a free tier; SWA gives global CDN + SPA routing fallback. |
