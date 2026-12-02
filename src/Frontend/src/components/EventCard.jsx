import { Link } from 'react-router-dom';
import { CATEGORY_ICONS } from '../utils/constants';
import { formatDateTime } from '../utils/format';
import { ProgressBar } from './ui';

export default function EventCard({ event }) {
  const used = event.capacity > 0 ? (event.confirmedCount / event.capacity) * 100 : 0;
  const full = event.availableSeats <= 0;

  return (
    <Link
      to={`/events/${event.id}`}
      className="card group flex flex-col p-5 transition hover:-translate-y-0.5 hover:border-brand-200 hover:shadow-md"
    >
      <div className="mb-3 flex items-center justify-between">
        <span className="inline-flex items-center gap-1.5 rounded-full bg-brand-50 px-2.5 py-1 text-xs font-medium text-brand-700">
          <span>{CATEGORY_ICONS[event.category] ?? '📌'}</span>
          {event.category}
        </span>
        {full ? (
          <span className="text-xs font-semibold text-amber-600">Full · waitlist open</span>
        ) : (
          <span className="text-xs font-medium text-emerald-600">{event.availableSeats} seats left</span>
        )}
      </div>

      <h3 className="text-lg font-semibold text-slate-900 group-hover:text-brand-700">{event.title}</h3>
      <p className="mt-1 line-clamp-2 text-sm text-slate-500">{event.description || 'No description provided.'}</p>

      <div className="mt-4 space-y-1 text-sm text-slate-600">
        <p>📅 {formatDateTime(event.startDate)}</p>
        <p>📍 {event.location}</p>
      </div>

      <div className="mt-auto pt-4">
        <ProgressBar value={used} />
        <p className="mt-1 text-xs text-slate-400">
          {event.confirmedCount} / {event.capacity} booked
        </p>
      </div>
    </Link>
  );
}
