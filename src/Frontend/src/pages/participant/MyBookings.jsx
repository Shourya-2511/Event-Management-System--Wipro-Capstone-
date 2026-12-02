import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { bookingsApi } from '../../api/endpoints';
import { Alert, EmptyState, PageHeader, Spinner, StatusBadge } from '../../components/ui';
import { errorMessage, formatDateTime } from '../../utils/format';

const TABS = ['All', 'Confirmed', 'Waitlisted', 'Cancelled'];

export default function MyBookings() {
  const [bookings, setBookings] = useState([]);
  const [tab, setTab] = useState('All');
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    try {
      setBookings(await bookingsApi.mine());
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const cancel = async (booking) => {
    if (!window.confirm(`Cancel your booking for "${booking.eventTitle}"?`)) return;
    setBusyId(booking.id);
    setError('');
    setMessage('');
    try {
      await bookingsApi.cancel(booking.id);
      setMessage('Booking cancelled. If anyone was on the waitlist, they have been given your seat.');
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusyId(null);
    }
  };

  if (loading) return <Spinner />;

  const now = new Date();
  const visible = tab === 'All' ? bookings : bookings.filter((b) => b.status === tab);

  return (
    <div>
      <PageHeader title="My bookings" subtitle="Your complete booking history" />
      <Alert type="success" onClose={() => setMessage('')}>{message}</Alert>
      <Alert onClose={() => setError('')}>{error}</Alert>

      <div className="mb-4 flex flex-wrap gap-2">
        {TABS.map((t) => (
          <button
            key={t}
            type="button"
            onClick={() => setTab(t)}
            className={`rounded-full px-4 py-1.5 text-sm font-medium ${
              tab === t ? 'bg-brand-600 text-white' : 'bg-white text-slate-600 ring-1 ring-slate-200 hover:bg-slate-50'
            }`}
          >
            {t}
          </button>
        ))}
      </div>

      {visible.length === 0 ? (
        <EmptyState
          title="No bookings here"
          message="Bookings you make will show up in this list."
          action={
            <Link to="/events" className="btn-primary">
              Browse events
            </Link>
          }
        />
      ) : (
        <div className="card overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200">
            <thead className="bg-slate-50">
              <tr>
                <th className="table-th">Event</th>
                <th className="table-th">Date</th>
                <th className="table-th">Booked on</th>
                <th className="table-th">Status</th>
                <th className="table-th" />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 bg-white">
              {visible.map((b) => {
                const canCancel =
                  b.status !== 'Cancelled' && b.eventStatus === 'Published' && new Date(b.eventStartDate) > now;
                return (
                  <tr key={b.id}>
                    <td className="table-td">
                      <Link to={`/events/${b.eventId}`} className="font-medium text-slate-900 hover:text-brand-700">
                        {b.eventTitle}
                      </Link>
                      <p className="text-xs text-slate-400">{b.eventLocation}</p>
                    </td>
                    <td className="table-td">{formatDateTime(b.eventStartDate)}</td>
                    <td className="table-td">{formatDateTime(b.bookedAt)}</td>
                    <td className="table-td">
                      <div className="flex items-center gap-2">
                        <StatusBadge status={b.status} />
                        {b.waitlistPosition && <span className="text-xs text-slate-500">#{b.waitlistPosition}</span>}
                        {b.eventStatus === 'Cancelled' && <span className="text-xs text-rose-600">Event cancelled</span>}
                        {b.attended && <span className="text-xs text-brand-600">✓ Attended</span>}
                      </div>
                    </td>
                    <td className="table-td text-right">
                      {canCancel && (
                        <button type="button" className="btn-secondary btn-sm" disabled={busyId === b.id} onClick={() => cancel(b)}>
                          {busyId === b.id ? 'Cancelling…' : 'Cancel'}
                        </button>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
