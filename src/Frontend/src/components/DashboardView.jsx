import { Link } from 'react-router-dom';
import { EmptyState, ProgressBar, StatCard, StatusBadge } from './ui';
import { formatDate, percent } from '../utils/format';

/** Shared stats + per-event breakdown used by Organiser and SuperAdmin dashboards. */
export default function DashboardView({ dashboard }) {
  if (!dashboard) return null;

  return (
    <>
      <div className="mb-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard label="Total events" value={dashboard.totalEvents} hint={`${dashboard.upcomingEvents} upcoming`} />
        <StatCard
          label="Registrations"
          value={dashboard.totalRegistrations}
          hint={`${dashboard.totalWaitlisted} waitlisted · ${dashboard.totalCancellations} cancelled`}
          accent="text-emerald-600"
        />
        <StatCard
          label="Capacity utilisation"
          value={percent(dashboard.capacityUtilisationPercent)}
          hint={`${dashboard.totalRegistrations} of ${dashboard.totalCapacity} seats`}
          accent="text-brand-600"
        />
        <StatCard label="Attended" value={dashboard.totalAttended} hint="Marked by organisers" accent="text-indigo-600" />
      </div>

      <div className="mb-8 grid grid-cols-2 gap-3 text-center text-sm sm:grid-cols-4">
        {[
          ['Draft', dashboard.draftEvents],
          ['Published', dashboard.publishedEvents],
          ['Completed', dashboard.completedEvents],
          ['Cancelled', dashboard.cancelledEvents],
        ].map(([label, count]) => (
          <div key={label} className="card flex items-center justify-between px-4 py-3">
            <StatusBadge status={label} />
            <span className="font-semibold text-slate-900">{count}</span>
          </div>
        ))}
      </div>

      <h2 className="mb-3 text-lg font-semibold text-slate-900">Per-event breakdown</h2>
      {dashboard.events.length === 0 ? (
        <EmptyState title="No events yet" message="Create your first event to start taking bookings." />
      ) : (
        <div className="card overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200">
            <thead className="bg-slate-50">
              <tr>
                <th className="table-th">Event</th>
                <th className="table-th">Date</th>
                <th className="table-th">Status</th>
                <th className="table-th">Confirmed</th>
                <th className="table-th">Waitlist</th>
                <th className="table-th">Attended</th>
                <th className="table-th w-48">Utilisation</th>
                <th className="table-th" />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 bg-white">
              {dashboard.events.map((e) => (
                <tr key={e.eventId}>
                  <td className="table-td font-medium text-slate-900">{e.title}</td>
                  <td className="table-td">{formatDate(e.startDate)}</td>
                  <td className="table-td">
                    <StatusBadge status={e.status} />
                  </td>
                  <td className="table-td">
                    {e.confirmed} / {e.capacity}
                  </td>
                  <td className="table-td">{e.waitlisted}</td>
                  <td className="table-td">{e.attended}</td>
                  <td className="table-td">
                    <div className="flex items-center gap-2">
                      <ProgressBar value={e.utilisationPercent} />
                      <span className="w-12 text-right text-xs text-slate-500">{percent(e.utilisationPercent)}</span>
                    </div>
                  </td>
                  <td className="table-td text-right">
                    <Link to={`/manage/events/${e.eventId}/attendance`} className="text-sm text-brand-600 hover:underline">
                      Attendance
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
