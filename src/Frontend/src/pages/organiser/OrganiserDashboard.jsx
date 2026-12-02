import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { reportsApi } from '../../api/endpoints';
import DashboardView from '../../components/DashboardView';
import { Alert, PageHeader, Spinner } from '../../components/ui';
import { errorMessage } from '../../utils/format';

export default function OrganiserDashboard() {
  const [dashboard, setDashboard] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    reportsApi
      .dashboard()
      .then(setDashboard)
      .catch((err) => setError(errorMessage(err)))
      .finally(() => setLoading(false));
  }, []);

  return (
    <div>
      <PageHeader
        title="Organiser dashboard"
        subtitle="Capacity, registrations and attendance for your events"
        actions={
          <>
            <Link to="/manage/events" className="btn-secondary">
              Manage events
            </Link>
            <Link to="/manage/events/new" className="btn-primary">
              + New event
            </Link>
          </>
        }
      />
      <Alert>{error}</Alert>
      {loading ? <Spinner /> : <DashboardView dashboard={dashboard} />}
    </div>
  );
}
