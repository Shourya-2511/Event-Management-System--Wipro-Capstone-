# API reference

Base URL: `http://localhost:5080` (local) or `https://<api-app>.azurewebsites.net` (Azure).
Interactive docs: **`/swagger`** – click *Authorize* and paste the token from `/api/auth/login`.

All errors are returned as RFC 7807 `application/problem+json`:

```json
{ "status": 409, "title": "Conflict", "detail": "You have already booked this event.", "traceId": "..." }
```

Enums are serialised as strings (`"Workshop"`, `"Published"`, `"Waitlisted"`). Dates are ISO-8601 UTC.

## Auth – `/api/auth`

| Method | Path | Role | Body / notes |
|---|---|---|---|
| POST | `/register` | anonymous | `{ fullName, email, password, phoneNumber? }` → `AuthResponse` (always Participant) |
| POST | `/login` | anonymous | `{ email, password }` → `{ token, expiresAt, user: { id, email, fullName, phoneNumber, role } }` |
| POST | `/forgot-password` | anonymous | `{ email }` → generic message (+ `resetToken` only in Development) |
| POST | `/reset-password` | anonymous | `{ email, token, newPassword }` |
| GET | `/me` | any | current profile |
| PUT | `/me` | any | `{ fullName, phoneNumber? }` |
| POST | `/change-password` | any | `{ currentPassword, newPassword }` → 204 |

## Events – `/api/events`

| Method | Path | Role | Notes |
|---|---|---|---|
| GET | `/` | anonymous | Published upcoming events. Query: `search, category, from, to, page, pageSize` → `PagedResult<EventDto>` |
| GET | `/{id}` | anonymous | Drafts only visible to owner/SuperAdmin |
| GET | `/managed` | Organiser, SuperAdmin | Organiser: own events; SuperAdmin: all. Query adds `status` |
| POST | `/` | Organiser, SuperAdmin | `{ title, description, category, startDate, endDate, location, capacity, publishNow }` → 201 |
| PUT | `/{id}` | owner / SuperAdmin | Same body (no `publishNow`). Capacity increase promotes the waitlist; cannot go below confirmed seats |
| POST | `/{id}/publish` | owner / SuperAdmin | Draft → Published |
| POST | `/{id}/cancel` | owner / SuperAdmin | Cancels event + all bookings, notifies participants |
| POST | `/{id}/complete` | owner / SuperAdmin | Published → Completed |
| DELETE | `/{id}` | owner / SuperAdmin | Only without active bookings (else 409 – cancel instead) |
| GET | `/{id}/attendance` | owner / SuperAdmin | `AttendanceReportDto` (participants, waitlist positions, attendance rate) |
| PUT | `/{id}/bookings/{bookingId}/attendance` | owner / SuperAdmin | `{ attended: true }` → 204 |

`EventDto`: `id, title, description, category, startDate, endDate, location, capacity, confirmedCount, availableSeats, status, organiserId, createdAt`

## Bookings – `/api/bookings`

| Method | Path | Role | Notes |
|---|---|---|---|
| POST | `/` | Participant | `{ eventId }` → 201 `BookingDto` with `status` = `Confirmed` or `Waitlisted` (+ `waitlistPosition`). 409 on duplicate / closed event |
| GET | `/mine` | Participant | Booking history |
| POST | `/{id}/cancel` | owner, event organiser, SuperAdmin | Frees the seat and auto-promotes the next waitlisted participant |

`BookingDto`: `id, eventId, eventTitle, eventStartDate, eventLocation, eventStatus, status, bookedAt, confirmedAt, cancelledAt, waitlistPosition, attended`

## Reports – `/api/reports` (Organiser, SuperAdmin)

| Method | Path | Notes |
|---|---|---|
| GET | `/dashboard` | `totalEvents, draft/published/cancelled/completed/upcomingEvents, totalCapacity, totalRegistrations, totalWaitlisted, totalCancellations, totalAttended, capacityUtilisationPercent, events[]` |
| GET | `/events/{eventId}/attendance` | same as `/api/events/{id}/attendance` |

## Admin – `/api/admin` (SuperAdmin)

| Method | Path | Notes |
|---|---|---|
| GET | `/users?search=&role=` | All users with role and status |
| PUT | `/users/{id}/role` | `{ role: "EventOrganiser" \| "Participant" }` |
| PUT | `/users/{id}/status` | `{ isActive: false }` – deactivated users cannot log in |
| GET | `/reports/system` | `{ dashboard, usersByRole, totalUsers }` |

## Notifications – `/api/notifications` (any signed-in user)

| Method | Path | Notes |
|---|---|---|
| GET | `/mine?take=50` | Latest notifications |
| POST | `/{id}/read` | Mark as read |

## Health

`GET /health` (anonymous)

```json
{ "status": "Healthy", "totalDurationMs": 12.3, "timestampUtc": "...", "checks": [ { "name": "database", "status": "Healthy" } ] }
```

## Quick curl walkthrough

```bash
API=http://localhost:5080
TOKEN=$(curl -s -X POST $API/api/auth/login -H "Content-Type: application/json" \
  -d '{"email":"participant@xyzevents.local","password":"Demo@12345"}' | jq -r .token)

EVENT=$(curl -s "$API/api/events?category=Workshop" | jq -r '.items[0].id')

curl -s -X POST $API/api/bookings -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" -d "{\"eventId\":\"$EVENT\"}" | jq
```
