import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { bookingsApi, eventsApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import EventCard from '../../components/EventCard';
import { Alert, EmptyState, PageHeader, Spinner, StatCard, StatusBadge } from '../../components/ui';
import { errorMessage, formatDateTime } from '../../utils/format';

export default function ParticipantDashboard() {
  const { user } = useAuth();
  const [bookings, setBookings] = useState([]);
  const [suggested, setSuggested] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    Promise.all([bookingsApi.mine(), eventsApi.browse({ page: 1, pageSize: 3 })])
      .then(([mine, upcoming]) => {
        setBookings(mine);
        setSuggested(upcoming.items);
      })
      .catch((err) => setError(errorMessage(err)))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <Spinner />;

  const now = new Date();
  const upcoming = bookings
    .filter((b) => b.status !== 'Cancelled' && new Date(b.eventStartDate) > now)
    .sort((a, b) => new Date(a.eventStartDate) - new Date(b.eventStartDate));
  const confirmed = bookings.filter((b) => b.status === 'Confirmed').length;
  const waitlisted = bookings.filter((b) => b.status === 'Waitlisted').length;
  const attended = bookings.filter((b) => b.attended).length;

  return (
    <div>
      <PageHeader
        title={`Hi, ${user.fullName.split(' ')[0]} 👋`}
        subtitle="Your bookings at a glance"
        actions={
          <Link to="/events" className="btn-primary">
            Browse events
          </Link>
        }
      />
      <Alert>{error}</Alert>

      <div className="mb-8 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard label="Upcoming" value={upcoming.length} />
        <StatCard label="Confirmed bookings" value={confirmed} accent="text-emerald-600" />
        <StatCard label="On waitlist" value={waitlisted} accent="text-amber-600" />
        <StatCard label="Events attended" value={attended} accent="text-brand-600" />
      </div>

      <section className="mb-10">
        <div className="mb-3 flex items-center justify-between">
          <h2 className="text-lg font-semibold text-slate-900">Your upcoming events</h2>
          <Link to="/my-bookings" className="text-sm text-brand-600 hover:underline">
            Full booking history →
          </Link>
        </div>
        {upcoming.length === 0 ? (
          <EmptyState title="No upcoming bookings" message="Find something interesting and reserve your seat." />
        ) : (
          <div className="card divide-y divide-slate-100">
            {upcoming.map((b) => (
              <Link key={b.id} to={`/events/${b.eventId}`} className="flex items-center justify-between gap-4 px-5 py-4 hover:bg-slate-50">
                <div>
                  <p className="font-medium text-slate-900">{b.eventTitle}</p>
                  <p className="text-sm text-slate-500">
                    {formatDateTime(b.eventStartDate)} · {b.eventLocation}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  {b.waitlistPosition && <span className="text-xs text-slate-500">#{b.waitlistPosition}</span>}
                  <StatusBadge status={b.status} />
                </div>
              </Link>
            ))}
          </div>
        )}
      </section>

      {suggested.length > 0 && (
        <section>
          <h2 className="mb-3 text-lg font-semibold text-slate-900">Coming up next</h2>
          <div className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
            {suggested.map((ev) => (
              <EventCard key={ev.id} event={ev} />
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
