namespace EventManagement.Domain.Enums;

public enum EventStatus
{
    Draft = 0,
    Published = 1,
    Cancelled = 2,
    Completed = 3
}

public enum EventCategory
{
    Conference = 0,
    Training = 1,
    Workshop = 2,
    Webinar = 3,
    Hackathon = 4,
    Cultural = 5,
    Other = 6
}

public enum BookingStatus
{
    Confirmed = 0,
    Waitlisted = 1,
    Cancelled = 2
}

public enum NotificationType
{
    Welcome = 0,
    BookingConfirmed = 1,
    BookingWaitlisted = 2,
    BookingCancelled = 3,
    PromotedFromWaitlist = 4,
    EventCancelled = 5,
    EventReminder = 6,
    PasswordReset = 7,
    RoleChanged = 8
}
