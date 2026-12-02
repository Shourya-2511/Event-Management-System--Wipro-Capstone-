const dateTimeFormatter = new Intl.DateTimeFormat(undefined, {
  dateStyle: 'medium',
  timeStyle: 'short',
});

const dateFormatter = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });

export function formatDateTime(value) {
  if (!value) return '—';
  return dateTimeFormatter.format(new Date(value));
}

export function formatDate(value) {
  if (!value) return '—';
  return dateFormatter.format(new Date(value));
}

/** ISO string (UTC) -> value for <input type="datetime-local"> in the user's local time. */
export function toLocalInputValue(value) {
  if (!value) return '';
  const d = new Date(value);
  const pad = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** Value of <input type="datetime-local"> (local time) -> ISO string in UTC for the API. */
export function fromLocalInputValue(value) {
  if (!value) return null;
  return new Date(value).toISOString();
}

export function percent(value) {
  const n = Number(value ?? 0);
  return `${n.toFixed(n % 1 === 0 ? 0 : 1)}%`;
}

/** Extracts a human readable message from an axios error carrying RFC 7807 ProblemDetails. */
export function errorMessage(error, fallback = 'Something went wrong. Please try again.') {
  const data = error?.response?.data;
  if (!error?.response) {
    return 'Cannot reach the server. Check that the API is running and VITE_API_BASE_URL is correct.';
  }
  if (data?.errors && typeof data.errors === 'object') {
    const first = Object.values(data.errors).flat()[0];
    if (first) return first;
  }
  return data?.detail || data?.title || fallback;
}
