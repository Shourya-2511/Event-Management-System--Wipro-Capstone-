import { useState } from 'react';
import { CATEGORIES } from '../utils/constants';
import { fromLocalInputValue, toLocalInputValue } from '../utils/format';

const empty = {
  title: '',
  description: '',
  category: 'Conference',
  startDate: '',
  endDate: '',
  location: '',
  capacity: 50,
};

export default function EventForm({ initial, onSubmit, submitting, isEdit = false, minCapacity = 1 }) {
  const [form, setForm] = useState(() =>
    initial
      ? {
          ...initial,
          startDate: toLocalInputValue(initial.startDate),
          endDate: toLocalInputValue(initial.endDate),
        }
      : empty,
  );
  const [publishNow, setPublishNow] = useState(false);
  const [localError, setLocalError] = useState('');

  const set = (field) => (e) => setForm((f) => ({ ...f, [field]: e.target.value }));

  const handleSubmit = (e) => {
    e.preventDefault();
    setLocalError('');

    if (!form.startDate || !form.endDate) {
      setLocalError('Start and end date are required.');
      return;
    }
    if (new Date(form.endDate) < new Date(form.startDate)) {
      setLocalError('End date must be after the start date.');
      return;
    }
    if (Number(form.capacity) < minCapacity) {
      setLocalError(`Capacity cannot be lower than ${minCapacity} (seats already confirmed).`);
      return;
    }

    onSubmit({
      title: form.title.trim(),
      description: form.description.trim(),
      category: form.category,
      startDate: fromLocalInputValue(form.startDate),
      endDate: fromLocalInputValue(form.endDate),
      location: form.location.trim(),
      capacity: Number(form.capacity),
      ...(isEdit ? {} : { publishNow }),
    });
  };

  return (
    <form onSubmit={handleSubmit} className="card space-y-5 p-6">
      {localError && <p className="rounded-md bg-rose-50 px-3 py-2 text-sm text-rose-700">{localError}</p>}

      <div>
        <label className="label" htmlFor="title">Title</label>
        <input id="title" className="input" required minLength={3} maxLength={200} value={form.title} onChange={set('title')} />
      </div>

      <div>
        <label className="label" htmlFor="description">Description</label>
        <textarea id="description" rows={4} maxLength={4000} className="input" value={form.description} onChange={set('description')} />
      </div>

      <div className="grid gap-5 sm:grid-cols-2">
        <div>
          <label className="label" htmlFor="category">Category</label>
          <select id="category" className="input" value={form.category} onChange={set('category')}>
            {CATEGORIES.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>
        <div>
          <label className="label" htmlFor="capacity">Capacity (seats)</label>
          <input
            id="capacity"
            type="number"
            min={minCapacity}
            max={100000}
            required
            className="input"
            value={form.capacity}
            onChange={set('capacity')}
          />
        </div>
      </div>

      <div className="grid gap-5 sm:grid-cols-2">
        <div>
          <label className="label" htmlFor="startDate">Starts</label>
          <input id="startDate" type="datetime-local" required className="input" value={form.startDate} onChange={set('startDate')} />
        </div>
        <div>
          <label className="label" htmlFor="endDate">Ends</label>
          <input id="endDate" type="datetime-local" required className="input" value={form.endDate} onChange={set('endDate')} />
        </div>
      </div>

      <div>
        <label className="label" htmlFor="location">Location</label>
        <input id="location" className="input" required maxLength={300} placeholder="Venue or online link" value={form.location} onChange={set('location')} />
      </div>

      {!isEdit && (
        <label className="flex items-center gap-2 text-sm text-slate-700">
          <input type="checkbox" className="h-4 w-4 rounded border-slate-300" checked={publishNow} onChange={(e) => setPublishNow(e.target.checked)} />
          Publish immediately (otherwise saved as Draft)
        </label>
      )}

      <div className="flex justify-end">
        <button type="submit" className="btn-primary" disabled={submitting}>
          {submitting ? 'Saving…' : isEdit ? 'Save changes' : 'Create event'}
        </button>
      </div>
    </form>
  );
}
