import { Link } from 'react-router-dom';

function Message({ code, title, text }) {
  return (
    <div className="mx-auto max-w-md py-20 text-center">
      <p className="text-5xl font-bold text-brand-600">{code}</p>
      <h1 className="mt-4 text-2xl font-semibold text-slate-900">{title}</h1>
      <p className="mt-2 text-sm text-slate-500">{text}</p>
      <Link to="/" className="btn-primary mt-6">
        Go home
      </Link>
    </div>
  );
}

export function NotFound() {
  return <Message code="404" title="Page not found" text="The page you are looking for does not exist." />;
}

export function Unauthorized() {
  return <Message code="403" title="Access denied" text="Your role does not have access to this page." />;
}
