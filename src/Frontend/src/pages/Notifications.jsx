import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { notificationsApi } from '../api/endpoints';
import { Alert, EmptyState, PageHeader, Spinner } from '../components/ui';
import { errorMessage, formatDateTime } from '../utils/format';

const ICONS = {
  Welcome: '👋',
  BookingConfirmed: '✅',
  BookingWaitlisted: '⏳',
  BookingCancelled: '❌',
  PromotedFromWaitlist: '🎉',
  EventCancelled: '🚫',
  EventReminder: '⏰',
  PasswordReset: '🔑',
  RoleChanged: '🛡️',
};

export default function Notifications() {
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const load = useCallback(async () => {
    try {
      setItems(await notificationsApi.mine());
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const markRead = async (n) => {
    if (n.isRead) return;
    try {
      await notificationsApi.markRead(n.id);
      setItems((list) => list.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
    } catch (err) {
      setError(errorMessage(err));
    }
  };

  if (loading) return <Spinner />;

  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="Notifications" subtitle="Booking confirmations, waitlist updates, reminders and alerts" />
      <Alert onClose={() => setError('')}>{error}</Alert>
      {items.length === 0 ? (
        <EmptyState title="You're all caught up" message="New notifications will appear here." />
      ) : (
        <ul className="card divide-y divide-slate-100">
          {items.map((n) => (
            <li
              key={n.id}
              onClick={() => markRead(n)}
              className={`flex cursor-pointer gap-4 px-5 py-4 ${n.isRead ? 'bg-white' : 'bg-brand-50/60'}`}
            >
              <span className="text-2xl">{ICONS[n.type] ?? '🔔'}</span>
              <div className="min-w-0 flex-1">
                <div className="flex items-start justify-between gap-3">
                  <p className={`text-sm ${n.isRead ? 'text-slate-700' : 'font-semibold text-slate-900'}`}>{n.subject}</p>
                  <span className="shrink-0 text-xs text-slate-400">{formatDateTime(n.createdAt)}</span>
                </div>
                <p className="mt-1 break-words text-sm text-slate-500">{n.message}</p>
                {n.eventId && (
                  <Link to={`/events/${n.eventId}`} className="mt-1 inline-block text-xs text-brand-600 hover:underline">
                    View event →
                  </Link>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
