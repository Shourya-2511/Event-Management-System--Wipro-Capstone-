import { useEffect, useState } from 'react';
import { eventsApi } from '../../api/endpoints';
import EventCard from '../../components/EventCard';
import { Alert, EmptyState, PageHeader, Pagination, Spinner } from '../../components/ui';
import { CATEGORIES } from '../../utils/constants';
import { errorMessage } from '../../utils/format';

const initialFilters = { search: '', category: '', from: '', to: '' };

export default function BrowseEvents() {
  const [filters, setFilters] = useState(initialFilters);
  const [applied, setApplied] = useState(initialFilters);
  const [page, setPage] = useState(1);
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError('');
    eventsApi
      .browse({
        search: applied.search,
        category: applied.category,
        from: applied.from ? new Date(`${applied.from}T00:00:00`).toISOString() : undefined,
        to: applied.to ? new Date(`${applied.to}T23:59:59`).toISOString() : undefined,
        page,
        pageSize: 9,
      })
      .then((data) => !cancelled && setResult(data))
      .catch((err) => !cancelled && setError(errorMessage(err)))
      .finally(() => !cancelled && setLoading(false));
    return () => {
      cancelled = true;
    };
  }, [applied, page]);

  const set = (field) => (e) => setFilters({ ...filters, [field]: e.target.value });

  const apply = (e) => {
    e.preventDefault();
    setPage(1);
    setApplied(filters);
  };

  const reset = () => {
    setFilters(initialFilters);
    setApplied(initialFilters);
    setPage(1);
  };

  return (
    <div>
      <PageHeader title="Upcoming events" subtitle="Conferences, trainings, workshops, webinars, hackathons and cultural events." />

      <form onSubmit={apply} className="card mb-6 grid gap-4 p-4 sm:grid-cols-2 lg:grid-cols-5">
        <div className="lg:col-span-2">
          <label className="label" htmlFor="search">Search</label>
          <input id="search" className="input" placeholder="Title, description or location" value={filters.search} onChange={set('search')} />
        </div>
        <div>
          <label className="label" htmlFor="category">Category</label>
          <select id="category" className="input" value={filters.category} onChange={set('category')}>
            <option value="">All categories</option>
            {CATEGORIES.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>
        <div>
          <label className="label" htmlFor="from">From</label>
          <input id="from" type="date" className="input" value={filters.from} onChange={set('from')} />
        </div>
        <div>
          <label className="label" htmlFor="to">To</label>
          <input id="to" type="date" className="input" value={filters.to} onChange={set('to')} />
        </div>
        <div className="flex gap-2 sm:col-span-2 lg:col-span-5 lg:justify-end">
          <button type="button" className="btn-secondary" onClick={reset}>
            Reset
          </button>
          <button type="submit" className="btn-primary">
            Apply filters
          </button>
        </div>
      </form>

      <Alert>{error}</Alert>

      {loading ? (
        <Spinner label="Loading events…" />
      ) : result && result.items.length > 0 ? (
        <>
          <p className="mb-3 text-sm text-slate-500">{result.totalCount} event(s) found</p>
          <div className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
            {result.items.map((ev) => (
              <EventCard key={ev.id} event={ev} />
            ))}
          </div>
          <Pagination page={result.page} totalPages={result.totalPages} onChange={setPage} />
        </>
      ) : (
        !error && <EmptyState title="No events found" message="Try changing the filters or check back later." />
      )}
    </div>
  );
}
