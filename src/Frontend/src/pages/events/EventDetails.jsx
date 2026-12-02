import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { bookingsApi, eventsApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { Alert, ProgressBar, Spinner, StatusBadge } from '../../components/ui';
import { CATEGORY_ICONS, ROLES } from '../../utils/constants';
import { errorMessage, formatDateTime } from '../../utils/format';

export default function EventDetails() {
  const { id } = useParams();
  const navigate = useNavigate();
  const { user, isAuthenticated, hasRole } = useAuth();
  const [event, setEvent] = useState(null);
  const [booking, setBooking] = useState(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const isParticipant = hasRole(ROLES.Participant);
  const canManage =
    event && (hasRole(ROLES.SuperAdmin) || (hasRole(ROLES.EventOrganiser) && event.organiserId === user?.id));

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const ev = await eventsApi.get(id);
      setEvent(ev);
      if (isParticipant) {
        const mine = await bookingsApi.mine();
        setBooking(mine.find((b) => b.eventId === id && b.status !== 'Cancelled') ?? null);
      }
    } catch (err) {
      setError(errorMessage(err, 'Event not found.'));
    } finally {
      setLoading(false);
    }
  }, [id, isParticipant]);

  useEffect(() => {
    load();
  }, [load]);

  const book = async () => {
    if (!isAuthenticated) {
      navigate('/login', { state: { from: `/events/${id}` } });
      return;
    }
    setBusy(true);
    setError('');
    setMessage('');
    try {
      const result = await bookingsApi.book(id);
      setMessage(
        result.status === 'Confirmed'
          ? '🎉 Your seat is confirmed! A confirmation has been sent to your notifications.'
          : `The event is full - you are #${result.waitlistPosition} on the waitlist. We'll confirm you automatically if a seat opens.`,
      );
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const cancelBooking = async () => {
    if (!booking || !window.confirm('Cancel your booking for this event?')) return;
    setBusy(true);
    setError('');
    setMessage('');
    try {
      await bookingsApi.cancel(booking.id);
      setMessage('Your booking has been cancelled.');
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  if (loading) return <Spinner />;
  if (!event) return <Alert>{error || 'Event not found.'}</Alert>;

  const used = event.capacity > 0 ? (event.confirmedCount / event.capacity) * 100 : 0;
  const bookable = event.status === 'Published' && new Date(event.startDate) > new Date();

  return (
    <div className="mx-auto max-w-4xl">
      <Link to="/events" className="text-sm text-brand-600 hover:underline">
        ← Back to events
      </Link>

      <div className="card mt-4 overflow-hidden">
        <div className="bg-gradient-to-r from-brand-600 to-brand-900 px-6 py-8 text-white sm:px-8">
          <div className="flex flex-wrap items-center gap-3 text-sm">
            <span className="rounded-full bg-white/15 px-3 py-1">
              {CATEGORY_ICONS[event.category]} {event.category}
            </span>
            <StatusBadge status={event.status} />
          </div>
          <h1 className="mt-4 text-3xl font-bold">{event.title}</h1>
          <p className="mt-2 text-brand-100">
            📅 {formatDateTime(event.startDate)} – {formatDateTime(event.endDate)}
          </p>
          <p className="text-brand-100">📍 {event.location}</p>
        </div>

        <div className="grid gap-8 p-6 sm:p-8 md:grid-cols-3">
          <div className="md:col-span-2">
            <h2 className="mb-2 font-semibold text-slate-900">About this event</h2>
            <p className="whitespace-pre-line text-sm leading-relaxed text-slate-600">
              {event.description || 'No description provided.'}
            </p>
          </div>

          <aside className="space-y-4">
            <div>
              <div className="mb-1 flex justify-between text-sm">
                <span className="text-slate-500">Seats booked</span>
                <span className="font-medium text-slate-900">
                  {event.confirmedCount} / {event.capacity}
                </span>
              </div>
              <ProgressBar value={used} />
              <p className="mt-1 text-xs text-slate-400">
                {event.availableSeats > 0 ? `${event.availableSeats} seats available` : 'Fully booked - waitlist open'}
              </p>
            </div>

            <Alert type="success" onClose={() => setMessage('')}>{message}</Alert>
            <Alert onClose={() => setError('')}>{error}</Alert>

            {booking ? (
              <div className="rounded-lg border border-slate-200 p-4">
                <p className="text-sm text-slate-500">Your booking</p>
                <div className="mt-1 flex items-center gap-2">
                  <StatusBadge status={booking.status} />
                  {booking.waitlistPosition && (
                    <span className="text-sm text-slate-600">#{booking.waitlistPosition} in line</span>
                  )}
                </div>
                {bookable && (
                  <button type="button" className="btn-danger mt-3 w-full" disabled={busy} onClick={cancelBooking}>
                    Cancel booking
                  </button>
                )}
              </div>
            ) : (
              (isParticipant || !isAuthenticated) &&
              bookable && (
                <button type="button" className="btn-primary w-full" disabled={busy} onClick={book}>
                  {busy
                    ? 'Booking…'
                    : !isAuthenticated
                      ? 'Log in to book'
                      : event.availableSeats > 0
                        ? 'Book a seat'
                        : 'Join waitlist'}
                </button>
              )
            )}

            {!bookable && !booking && (
              <p className="text-sm text-slate-500">This event is not open for booking.</p>
            )}

            {canManage && (
              <div className="flex flex-col gap-2 border-t border-slate-100 pt-4">
                <Link to={`/manage/events/${event.id}/edit`} className="btn-secondary">
                  Edit event
                </Link>
                <Link to={`/manage/events/${event.id}/attendance`} className="btn-secondary">
                  Participants & attendance
                </Link>
              </div>
            )}
          </aside>
        </div>
      </div>
    </div>
  );
}
