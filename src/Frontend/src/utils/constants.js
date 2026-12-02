export const ROLES = {
  SuperAdmin: 'SuperAdmin',
  EventOrganiser: 'EventOrganiser',
  Participant: 'Participant',
};

export const ROLE_LABELS = {
  SuperAdmin: 'Super Admin',
  EventOrganiser: 'Event Organiser',
  Participant: 'Participant',
};

export const CATEGORIES = ['Conference', 'Training', 'Workshop', 'Webinar', 'Hackathon', 'Cultural', 'Other'];

export const EVENT_STATUSES = ['Draft', 'Published', 'Cancelled', 'Completed'];

export const STATUS_STYLES = {
  // event statuses
  Draft: 'bg-slate-100 text-slate-700 ring-slate-300',
  Published: 'bg-emerald-50 text-emerald-700 ring-emerald-200',
  Cancelled: 'bg-rose-50 text-rose-700 ring-rose-200',
  Completed: 'bg-indigo-50 text-indigo-700 ring-indigo-200',
  // booking statuses
  Confirmed: 'bg-emerald-50 text-emerald-700 ring-emerald-200',
  Waitlisted: 'bg-amber-50 text-amber-700 ring-amber-200',
};

export const CATEGORY_ICONS = {
  Conference: '🎤',
  Training: '📘',
  Workshop: '🛠️',
  Webinar: '💻',
  Hackathon: '⚡',
  Cultural: '🎉',
  Other: '📌',
};
