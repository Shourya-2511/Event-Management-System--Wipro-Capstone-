using EventManagement.Application.Common.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public interface IWaitlistPromoter
{
    /// <summary>
    /// Fills every free seat of <paramref name="ev"/> from its waitlist (first come, first served).
    /// Must be called inside the caller's transaction; the caller saves changes.
    /// </summary>
    Task<IReadOnlyList<Booking>> PromoteAsync(Event ev, CancellationToken ct = default);
}

public sealed class WaitlistPromoter : IWaitlistPromoter
{
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;

    public WaitlistPromoter(IUnitOfWork uow, IDateTimeProvider clock)
    {
        _uow = uow;
        _clock = clock;
    }

    public async Task<IReadOnlyList<Booking>> PromoteAsync(Event ev, CancellationToken ct = default)
    {
        if (ev.Status != EventStatus.Published || ev.AvailableSeats <= 0)
        {
            return Array.Empty<Booking>();
        }

        var now = _clock.UtcNow;
        var candidates = await _uow.Bookings.GetWaitlistAsync(ev.Id, ev.AvailableSeats, ct);
        var promoted = new List<Booking>();

        foreach (var booking in candidates)
        {
            if (!ev.TryReserveSeat())
            {
                break;
            }

            booking.PromoteFromWaitlist(now);
            _uow.Bookings.Update(booking);
            promoted.Add(booking);
        }

        if (promoted.Count > 0)
        {
            _uow.Events.Update(ev);
        }

        return promoted;
    }
}
