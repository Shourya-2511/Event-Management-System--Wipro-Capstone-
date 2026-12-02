import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { bookingsApi, eventsApi } from '../../api/endpoints';
import { Alert, EmptyState, PageHeader, Spinner, StatCard, StatusBadge } from '../../components/ui';
import { errorMessage, formatDateTime, percent } from '../../utils/format';

function toCsv(report) {
  const header = ['Name', 'Email', 'Status', 'Waitlist position', 'Booked at', 'Attended'];
  const rows = report.attendees.map((a) => [
    a.fullName,
    a.email,
    a.status,
    a.waitlistPosition ?? '',
    new Date(a.bookedAt).toISOString(),
    a.attended ? 'Yes' : 'No',
  ]);
  return [header, ...rows].map((r) => r.map((v) => `"${String(v).replace(/"/g, '""')}"`).join(',')).join('\n');
}

export default function EventAttendance() {
  const { id } = useParams();
  const [report, setReport] = useState(null);
  const [filter, setFilter] = useState('All');
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    try {
      setReport(await eventsApi.attendance(id));
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => {
    load();
  }, [load]);

  const visible = useMemo(() => {
    if (!report) return [];
    return filter === 'All' ? report.attendees : report.attendees.filter((a) => a.status === filter);
  }, [report, filter]);

  const toggleAttendance = async (attendee) => {
    setBusyId(attendee.bookingId);
    setError('');
    try {
      await eventsApi.markAttendance(id, attendee.bookingId, !attendee.attended);
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusyId(null);
    }
  };

  const cancelBooking = async (attendee) => {
    if (!window.confirm(`Cancel the booking of ${attendee.fullName}? The next person on the waitlist will be confirmed.`)) return;
    setBusyId(attendee.bookingId);
    setError('');
    setMessage('');
    try {
      await bookingsApi.cancel(attendee.bookingId);
      setMessage(`Booking of ${attendee.fullName} cancelled.`);
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusyId(null);
    }
  };

  const downloadCsv = () => {
    const blob = new Blob([toCsv(report)], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `attendance-${report.eventTitle.replace(/[^a-z0-9]+/gi, '-').toLowerCase()}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  };

  if (loading) return <Spinner />;
  if (!report) return <Alert>{error || 'Report not available.'}</Alert>;

  const eventOpen = report.status === 'Published' && new Date(report.startDate) > new Date();

  return (
    <div>
      <Link to="/manage/events" className="text-sm text-brand-600 hover:underline">
        ← Back to events
      </Link>
      <div className="mt-3">
        <PageHeader
          title={report.eventTitle}
          subtitle={`${formatDateTime(report.startDate)} · ${report.location}`}
          actions={
            <>
              <StatusBadge status={report.status} />
              <button type="button" className="btn-secondary" onClick={downloadCsv} disabled={report.attendees.length === 0}>
                Export CSV
              </button>
            </>
          }
        />
      </div>

      <Alert type="success" onClose={() => setMessage('')}>{message}</Alert>
      <Alert onClose={() => setError('')}>{error}</Alert>

      <div className="mb-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard label="Confirmed" value={`${report.confirmed} / ${report.capacity}`} accent="text-emerald-600" />
        <StatCard label="Waitlisted" value={report.waitlisted} accent="text-amber-600" />
        <StatCard label="Attended" value={report.attended} accent="text-brand-600" />
        <StatCard label="Attendance rate" value={percent(report.attendanceRatePercent)} hint="Attended / confirmed" />
      </div>

      <div className="mb-4 flex flex-wrap gap-2">
        {['All', 'Confirmed', 'Waitlisted', 'Cancelled'].map((t) => (
          <button
            key={t}
            type="button"
            onClick={() => setFilter(t)}
            className={`rounded-full px-4 py-1.5 text-sm font-medium ${
              filter === t ? 'bg-brand-600 text-white' : 'bg-white text-slate-600 ring-1 ring-slate-200 hover:bg-slate-50'
            }`}
          >
            {t}
          </button>
        ))}
      </div>

      {visible.length === 0 ? (
        <EmptyState title="No participants" message="Bookings for this event will appear here." />
      ) : (
        <div className="card overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200">
            <thead className="bg-slate-50">
              <tr>
                <th className="table-th">Participant</th>
                <th className="table-th">Status</th>
                <th className="table-th">Booked</th>
                <th className="table-th">Attended</th>
                <th className="table-th" />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 bg-white">
              {visible.map((a) => (
                <tr key={a.bookingId}>
                  <td className="table-td">
                    <p className="font-medium text-slate-900">{a.fullName}</p>
                    <p className="text-xs text-slate-400">{a.email}</p>
                  </td>
                  <td className="table-td">
                    <div className="flex items-center gap-2">
                      <StatusBadge status={a.status} />
                      {a.waitlistPosition && <span className="text-xs text-slate-500">#{a.waitlistPosition}</span>}
                    </div>
                  </td>
                  <td className="table-td">{formatDateTime(a.bookedAt)}</td>
                  <td className="table-td">
                    {a.status === 'Confirmed' ? (
                      <label className="inline-flex cursor-pointer items-center gap-2">
                        <input
                          type="checkbox"
                          className="h-4 w-4 rounded border-slate-300"
                          checked={a.attended}
                          disabled={busyId === a.bookingId}
                          onChange={() => toggleAttendance(a)}
                        />
                        <span className="text-xs text-slate-500">{a.attended ? 'Present' : 'Not marked'}</span>
                      </label>
                    ) : (
                      <span className="text-xs text-slate-400">—</span>
                    )}
                  </td>
                  <td className="table-td text-right">
                    {eventOpen && a.status !== 'Cancelled' && (
                      <button
                        type="button"
                        className="btn-secondary btn-sm"
                        disabled={busyId === a.bookingId}
                        onClick={() => cancelBooking(a)}
                      >
                        Cancel booking
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
