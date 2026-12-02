import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { eventsApi } from '../../api/endpoints';
import EventForm from '../../components/EventForm';
import { Alert, PageHeader, Spinner } from '../../components/ui';
import { errorMessage } from '../../utils/format';

/** Create (/manage/events/new) or edit (/manage/events/:id/edit) an event. */
export default function EventEditor() {
  const { id } = useParams();
  const isEdit = Boolean(id);
  const navigate = useNavigate();
  const [event, setEvent] = useState(null);
  const [loading, setLoading] = useState(isEdit);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    if (!isEdit) return;
    eventsApi
      .get(id)
      .then(setEvent)
      .catch((err) => setError(errorMessage(err)))
      .finally(() => setLoading(false));
  }, [id, isEdit]);

  const handleSubmit = async (payload) => {
    setSubmitting(true);
    setError('');
    try {
      const saved = isEdit ? await eventsApi.update(id, payload) : await eventsApi.create(payload);
      navigate(`/events/${saved.id}`);
    } catch (err) {
      setError(errorMessage(err));
      window.scrollTo({ top: 0, behavior: 'smooth' });
    } finally {
      setSubmitting(false);
    }
  };

  if (loading) return <Spinner />;

  return (
    <div className="mx-auto max-w-3xl">
      <Link to="/manage/events" className="text-sm text-brand-600 hover:underline">
        ← Back to events
      </Link>
      <div className="mt-3">
        <PageHeader
          title={isEdit ? 'Edit event' : 'Create event'}
          subtitle={
            isEdit
              ? 'Increasing capacity automatically confirms people from the waitlist.'
              : 'New events are saved as Draft unless you publish immediately.'
          }
        />
      </div>
      <Alert onClose={() => setError('')}>{error}</Alert>
      {(!isEdit || event) && (
        <EventForm
          initial={event}
          isEdit={isEdit}
          submitting={submitting}
          minCapacity={Math.max(1, event?.confirmedCount ?? 1)}
          onSubmit={handleSubmit}
        />
      )}
    </div>
  );
}
