export default function AuthCard({ title, subtitle, children, footer }) {
  return (
    <div className="mx-auto max-w-md py-8">
      <div className="card p-8">
        <div className="mb-6 text-center">
          <img src="/favicon.svg" alt="" className="mx-auto mb-3 h-12 w-12" />
          <h1 className="text-2xl font-bold text-slate-900">{title}</h1>
          {subtitle && <p className="mt-1 text-sm text-slate-500">{subtitle}</p>}
        </div>
        {children}
      </div>
      {footer && <div className="mt-4 text-center text-sm text-slate-500">{footer}</div>}
    </div>
  );
}
