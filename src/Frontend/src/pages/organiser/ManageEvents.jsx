import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { eventsApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { Alert, EmptyState, PageHeader, Pagination, Spinner, StatusBadge } from '../../components/ui';
import { EVENT_STATUSES, ROLES } from '../../utils/constants';
import { errorMessage, formatDateTime } from '../../utils/format';

export default function ManageEvents() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole(ROLES.SuperAdmin);
  const [status, setStatus] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    try {
      setResult(await eventsApi.managed({ status, search, page, pageSize: 15 }));
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, [status, search, page]);

  useEffect(() => {
    load();
  }, [load]);

  const run = async (ev, action, confirmText, successText) => {
    if (confirmText && !window.confirm(confirmText)) return;
    setBusyId(ev.id);
    setError('');
    setMessage('');
    try {
      await action(ev.id);
      setMessage(successText);
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <div>
      <PageHeader
        title={isAdmin ? 'All events' : 'My events'}
        subtitle="Create, publish, edit, cancel and track capacity"
        actions={
          <Link to="/manage/events/new" className="btn-primary">
            + New event
          </Link>
        }
      />
      <Alert type="success" onClose={() => setMessage('')}>{message}</Alert>
      <Alert onClose={() => setError('')}>{error}</Alert>

      <div className="mb-4 flex flex-wrap gap-3">
        <input
          className="input max-w-xs"
          placeholder="Search…"
          value={search}
          onChange={(e) => {
            setPage(1);
            setSearch(e.target.value);
          }}
        />
        <select
          className="input max-w-[12rem]"
          value={status}
          onChange={(e) => {
            setPage(1);
            setStatus(e.target.value);
          }}
        >
          <option value="">All statuses</option>
          {EVENT_STATUSES.map((s) => (
            <option key={s} value={s}>
              {s}
            </option>
          ))}
        </select>
      </div>

      {loading && !result ? (
        <Spinner />
      ) : !result || result.items.length === 0 ? (
        <EmptyState
          title="No events"
          message="Events you create appear here. New events start as drafts until you publish them."
          action={
            <Link to="/manage/events/new" className="btn-primary">
              Create event
            </Link>
          }
        />
      ) : (
        <>
          <div className="card overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200">
              <thead className="bg-slate-50">
                <tr>
                  <th className="table-th">Event</th>
                  <th className="table-th">Starts</th>
                  <th className="table-th">Status</th>
                  <th className="table-th">Seats</th>
                  <th className="table-th text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {result.items.map((ev) => {
                  const busy = busyId === ev.id;
                  const editable = ev.status === 'Draft' || ev.status === 'Published';
                  return (
                    <tr key={ev.id}>
                      <td className="table-td">
                        <Link to={`/events/${ev.id}`} className="font-medium text-slate-900 hover:text-brand-700">
                          {ev.title}
                        </Link>
                        <p className="text-xs text-slate-400">
                          {ev.category} · {ev.location}
                        </p>
                      </td>
                      <td className="table-td">{formatDateTime(ev.startDate)}</td>
                      <td className="table-td">
                        <StatusBadge status={ev.status} />
                      </td>
                      <td className="table-td">
                        {ev.confirmedCount} / {ev.capacity}
                      </td>
                      <td className="table-td">
                        <div className="flex justify-end gap-2">
                          {ev.status === 'Draft' && (
                            <button
                              type="button"
                              className="btn-primary btn-sm"
                              disabled={busy}
                              onClick={() => run(ev, eventsApi.publish, null, `"${ev.title}" is now published.`)}
                            >
                              Publish
                            </button>
                          )}
                          {editable && (
                            <Link to={`/manage/events/${ev.id}/edit`} className="btn-secondary btn-sm">
                              Edit
                            </Link>
                          )}
                          <Link to={`/manage/events/${ev.id}/attendance`} className="btn-secondary btn-sm">
                            Participants
                          </Link>
                          {ev.status === 'Published' && new Date(ev.endDate) < new Date() && (
                            <button
                              type="button"
                              className="btn-secondary btn-sm"
                              disabled={busy}
                              onClick={() => run(ev, eventsApi.complete, null, `"${ev.title}" marked as completed.`)}
                            >
                              Complete
                            </button>
                          )}
                          {editable && (
                            <button
                              type="button"
                              className="btn-danger btn-sm"
                              disabled={busy}
                              onClick={() =>
                                run(
                                  ev,
                                  eventsApi.cancel,
                                  `Cancel "${ev.title}"? All bookings will be cancelled and participants notified.`,
                                  `"${ev.title}" was cancelled.`,
                                )
                              }
                            >
                              Cancel
                            </button>
                          )}
                          {ev.status === 'Draft' && (
                            <button
                              type="button"
                              className="btn-secondary btn-sm text-rose-600"
                              disabled={busy}
                              onClick={() => run(ev, eventsApi.remove, `Delete draft "${ev.title}"?`, 'Draft deleted.')}
                            >
                              Delete
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <Pagination page={result.page} totalPages={result.totalPages} onChange={setPage} />
        </>
      )}
    </div>
  );
}
