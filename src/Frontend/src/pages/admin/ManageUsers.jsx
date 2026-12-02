import { useCallback, useEffect, useState } from 'react';
import { adminApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { Alert, EmptyState, PageHeader, Spinner } from '../../components/ui';
import { ROLE_LABELS, ROLES } from '../../utils/constants';
import { errorMessage, formatDate } from '../../utils/format';

const ASSIGNABLE = [ROLES.EventOrganiser, ROLES.Participant];

export default function ManageUsers() {
  const { user: me } = useAuth();
  const [users, setUsers] = useState([]);
  const [search, setSearch] = useState('');
  const [role, setRole] = useState('');
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    try {
      setUsers(await adminApi.users({ search, role }));
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, [search, role]);

  useEffect(() => {
    const t = setTimeout(load, 250); // debounce typing
    return () => clearTimeout(t);
  }, [load]);

  const changeRole = async (u, newRole) => {
    if (newRole === u.role) return;
    setBusyId(u.id);
    setError('');
    setMessage('');
    try {
      await adminApi.changeRole(u.id, newRole);
      setMessage(`${u.fullName} is now ${ROLE_LABELS[newRole]}. They need to sign in again to see the new dashboard.`);
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusyId(null);
    }
  };

  const toggleActive = async (u) => {
    setBusyId(u.id);
    setError('');
    setMessage('');
    try {
      await adminApi.setStatus(u.id, !u.isActive);
      setMessage(`${u.fullName} has been ${u.isActive ? 'deactivated' : 'activated'}.`);
      await load();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setBusyId(null);
    }
  };

  return (
    <div>
      <PageHeader title="Users & roles" subtitle="Promote participants to event organisers, or deactivate accounts" />
      <Alert type="success" onClose={() => setMessage('')}>{message}</Alert>
      <Alert onClose={() => setError('')}>{error}</Alert>

      <div className="mb-4 flex flex-wrap gap-3">
        <input className="input max-w-xs" placeholder="Search name or email…" value={search} onChange={(e) => setSearch(e.target.value)} />
        <select className="input max-w-[14rem]" value={role} onChange={(e) => setRole(e.target.value)}>
          <option value="">All roles</option>
          {Object.values(ROLES).map((r) => (
            <option key={r} value={r}>
              {ROLE_LABELS[r]}
            </option>
          ))}
        </select>
      </div>

      {loading ? (
        <Spinner />
      ) : users.length === 0 ? (
        <EmptyState title="No users found" />
      ) : (
        <div className="card overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200">
            <thead className="bg-slate-50">
              <tr>
                <th className="table-th">User</th>
                <th className="table-th">Role</th>
                <th className="table-th">Joined</th>
                <th className="table-th">Status</th>
                <th className="table-th" />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 bg-white">
              {users.map((u) => {
                const locked = u.role === ROLES.SuperAdmin || u.id === me?.id;
                return (
                  <tr key={u.id}>
                    <td className="table-td">
                      <p className="font-medium text-slate-900">{u.fullName}</p>
                      <p className="text-xs text-slate-400">{u.email}</p>
                    </td>
                    <td className="table-td">
                      {locked ? (
                        <span className="text-sm font-medium text-slate-700">{ROLE_LABELS[u.role] ?? u.role}</span>
                      ) : (
                        <select
                          className="input py-1.5"
                          value={u.role}
                          disabled={busyId === u.id}
                          onChange={(e) => changeRole(u, e.target.value)}
                        >
                          {ASSIGNABLE.map((r) => (
                            <option key={r} value={r}>
                              {ROLE_LABELS[r]}
                            </option>
                          ))}
                        </select>
                      )}
                    </td>
                    <td className="table-td">{formatDate(u.createdAt)}</td>
                    <td className="table-td">
                      <span className={`text-xs font-medium ${u.isActive ? 'text-emerald-600' : 'text-rose-600'}`}>
                        {u.isActive ? 'Active' : 'Deactivated'}
                      </span>
                    </td>
                    <td className="table-td text-right">
                      {!locked && (
                        <button type="button" className="btn-secondary btn-sm" disabled={busyId === u.id} onClick={() => toggleActive(u)}>
                          {u.isActive ? 'Deactivate' : 'Activate'}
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
