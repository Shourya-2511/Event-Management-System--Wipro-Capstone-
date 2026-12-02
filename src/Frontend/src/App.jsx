import { Navigate, Route, Routes } from 'react-router-dom';
import Layout from './components/Layout';
import ProtectedRoute from './components/ProtectedRoute';
import { useAuth } from './context/AuthContext';
import { ROLES } from './utils/constants';

import Login from './pages/auth/Login';
import Register from './pages/auth/Register';
import ForgotPassword from './pages/auth/ForgotPassword';
import ResetPassword from './pages/auth/ResetPassword';
import BrowseEvents from './pages/events/BrowseEvents';
import EventDetails from './pages/events/EventDetails';
import Dashboard from './pages/Dashboard';
import MyBookings from './pages/participant/MyBookings';
import ManageEvents from './pages/organiser/ManageEvents';
import EventEditor from './pages/organiser/EventEditor';
import EventAttendance from './pages/organiser/EventAttendance';
import ManageUsers from './pages/admin/ManageUsers';
import Profile from './pages/Profile';
import Notifications from './pages/Notifications';
import { NotFound, Unauthorized } from './pages/ErrorPages';

function Home() {
  const { isAuthenticated } = useAuth();
  return <Navigate to={isAuthenticated ? '/dashboard' : '/events'} replace />;
}

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        {/* Public */}
        <Route index element={<Home />} />
        <Route path="/events" element={<BrowseEvents />} />
        <Route path="/events/:id" element={<EventDetails />} />
        <Route path="/login" element={<Login />} />
        <Route path="/register" element={<Register />} />
        <Route path="/forgot-password" element={<ForgotPassword />} />
        <Route path="/reset-password" element={<ResetPassword />} />
        <Route path="/unauthorized" element={<Unauthorized />} />

        {/* Any signed-in user */}
        <Route element={<ProtectedRoute />}>
          <Route path="/dashboard" element={<Dashboard />} />
          <Route path="/profile" element={<Profile />} />
          <Route path="/notifications" element={<Notifications />} />
        </Route>

        {/* Participant */}
        <Route element={<ProtectedRoute roles={[ROLES.Participant]} />}>
          <Route path="/my-bookings" element={<MyBookings />} />
        </Route>

        {/* Organiser + SuperAdmin */}
        <Route element={<ProtectedRoute roles={[ROLES.EventOrganiser, ROLES.SuperAdmin]} />}>
          <Route path="/manage/events" element={<ManageEvents />} />
          <Route path="/manage/events/new" element={<EventEditor />} />
          <Route path="/manage/events/:id/edit" element={<EventEditor />} />
          <Route path="/manage/events/:id/attendance" element={<EventAttendance />} />
        </Route>

        {/* SuperAdmin */}
        <Route element={<ProtectedRoute roles={[ROLES.SuperAdmin]} />}>
          <Route path="/admin/users" element={<ManageUsers />} />
        </Route>

        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  );
}
