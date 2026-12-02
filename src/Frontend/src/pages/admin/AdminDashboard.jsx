import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { adminApi } from '../../api/endpoints';
import DashboardView from '../../components/DashboardView';
import { Alert, PageHeader, Spinner, StatCard } from '../../components/ui';
import { ROLE_LABELS } from '../../utils/constants';
import { errorMessage } from '../../utils/format';

export default function AdminDashboard() {
  const [report, setReport] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    adminApi
      .systemReport()
      .then(setReport)
      .catch((err) => setError(errorMessage(err)))
      .finally(() => setLoading(false));
  }, []);

  return (
    <div>
      <PageHeader
        title="System overview"
        subtitle="All events, registrations and users across XYZ Events"
        actions={
          <>
            <Link to="/admin/users" className="btn-secondary">
              Manage users
            </Link>
            <Link to="/manage/events/new" className="btn-primary">
              + New event
            </Link>
          </>
        }
      />
      <Alert>{error}</Alert>

      {loading ? (
        <Spinner />
      ) : (
        report && (
          <>
            <h2 className="mb-3 text-lg font-semibold text-slate-900">Users</h2>
            <div className="mb-8 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <StatCard label="Total users" value={report.totalUsers} />
              {Object.entries(report.usersByRole).map(([role, count]) => (
                <StatCard key={role} label={ROLE_LABELS[role] ?? role} value={count} />
              ))}
            </div>
            <h2 className="mb-3 text-lg font-semibold text-slate-900">Events</h2>
            <DashboardView dashboard={report.dashboard} />
          </>
        )
      )}
    </div>
  );
}
