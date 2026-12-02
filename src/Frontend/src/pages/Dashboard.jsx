import { useAuth } from '../context/AuthContext';
import { ROLES } from '../utils/constants';
import ParticipantDashboard from './participant/ParticipantDashboard';
import OrganiserDashboard from './organiser/OrganiserDashboard';
import AdminDashboard from './admin/AdminDashboard';

/** Role-based landing page. */
export default function Dashboard() {
  const { role } = useAuth();

  switch (role) {
    case ROLES.SuperAdmin:
      return <AdminDashboard />;
    case ROLES.EventOrganiser:
      return <OrganiserDashboard />;
    default:
      return <ParticipantDashboard />;
  }
}
