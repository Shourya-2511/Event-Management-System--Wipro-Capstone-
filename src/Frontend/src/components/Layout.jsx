import { useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { ROLES, ROLE_LABELS } from '../utils/constants';

function navItemsFor(role) {
  const common = [{ to: '/events', label: 'Browse events' }];
  switch (role) {
    case ROLES.SuperAdmin:
      return [
        { to: '/dashboard', label: 'Dashboard' },
        { to: '/manage/events', label: 'All events' },
        { to: '/admin/users', label: 'Users' },
        ...common,
      ];
    case ROLES.EventOrganiser:
      return [
        { to: '/dashboard', label: 'Dashboard' },
        { to: '/manage/events', label: 'My events' },
        ...common,
      ];
    case ROLES.Participant:
      return [
        { to: '/dashboard', label: 'Dashboard' },
        ...common,
        { to: '/my-bookings', label: 'My bookings' },
      ];
    default:
      return common;
  }
}

const linkClass = ({ isActive }) =>
  `rounded-md px-3 py-2 text-sm font-medium transition ${
    isActive ? 'bg-brand-50 text-brand-700' : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
  }`;

export default function Layout() {
  const { user, isAuthenticated, logout } = useAuth();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const items = navItemsFor(user?.role);

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  return (
    <div className="flex min-h-screen flex-col">
      <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/90 backdrop-blur">
        <div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-4 sm:px-6">
          <div className="flex items-center gap-8">
            <Link to="/" className="flex items-center gap-2 text-lg font-bold text-slate-900">
              <img src="/favicon.svg" alt="" className="h-8 w-8" />
              XYZ Events
            </Link>
            <nav className="hidden items-center gap-1 md:flex">
              {items.map((item) => (
                <NavLink key={item.to} to={item.to} className={linkClass}>
                  {item.label}
                </NavLink>
              ))}
            </nav>
          </div>

          <div className="hidden items-center gap-3 md:flex">
            {isAuthenticated ? (
              <>
                <NavLink to="/notifications" className={linkClass} title="Notifications">
                  🔔
                </NavLink>
                <NavLink to="/profile" className="text-right">
                  <span className="block text-sm font-medium text-slate-900">{user.fullName}</span>
                  <span className="block text-xs text-slate-500">{ROLE_LABELS[user.role] ?? user.role}</span>
                </NavLink>
                <button type="button" onClick={handleLogout} className="btn-secondary btn-sm">
                  Log out
                </button>
              </>
            ) : (
              <>
                <Link to="/login" className="btn-secondary btn-sm">
                  Log in
                </Link>
                <Link to="/register" className="btn-primary btn-sm">
                  Sign up
                </Link>
              </>
            )}
          </div>

          <button
            type="button"
            className="rounded-md p-2 text-slate-600 hover:bg-slate-100 md:hidden"
            onClick={() => setOpen((o) => !o)}
            aria-label="Toggle menu"
          >
            ☰
          </button>
        </div>

        {open && (
          <div className="border-t border-slate-200 bg-white px-4 py-3 md:hidden">
            <nav className="flex flex-col gap-1" onClick={() => setOpen(false)}>
              {items.map((item) => (
                <NavLink key={item.to} to={item.to} className={linkClass}>
                  {item.label}
                </NavLink>
              ))}
              {isAuthenticated ? (
                <>
                  <NavLink to="/notifications" className={linkClass}>
                    Notifications
                  </NavLink>
                  <NavLink to="/profile" className={linkClass}>
                    Profile
                  </NavLink>
                  <button type="button" onClick={handleLogout} className="btn-secondary btn-sm mt-2">
                    Log out
                  </button>
                </>
              ) : (
                <>
                  <NavLink to="/login" className={linkClass}>
                    Log in
                  </NavLink>
                  <NavLink to="/register" className={linkClass}>
                    Sign up
                  </NavLink>
                </>
              )}
            </nav>
          </div>
        )}
      </header>

      <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-8 sm:px-6">
        <Outlet />
      </main>

      <footer className="border-t border-slate-200 bg-white py-6 text-center text-xs text-slate-400">
        © {new Date().getFullYear()} XYZ Events Pvt Ltd · Event Management System
      </footer>
    </div>
  );
}
