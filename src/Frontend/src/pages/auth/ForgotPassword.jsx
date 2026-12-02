import { useState } from 'react';
import { Link } from 'react-router-dom';
import { authApi } from '../../api/endpoints';
import { Alert } from '../../components/ui';
import { errorMessage } from '../../utils/format';
import AuthCard from './AuthCard';

export default function ForgotPassword() {
  const [email, setEmail] = useState('');
  const [result, setResult] = useState(null);
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError('');
    setSubmitting(true);
    try {
      setResult(await authApi.forgotPassword(email));
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthCard
      title="Forgot password"
      subtitle="We'll send you a link to reset it"
      footer={
        <Link to="/login" className="font-medium text-brand-600 hover:underline">
          Back to sign in
        </Link>
      }
    >
      <Alert onClose={() => setError('')}>{error}</Alert>

      {result ? (
        <div className="space-y-4">
          <Alert type="success">{result.message}</Alert>
          {result.resetToken && (
            // Only returned when Auth:ExposeResetTokenInResponse=true (local development without SMTP).
            <Alert type="info">
              <p className="font-medium">Development mode</p>
              <Link
                className="mt-1 inline-block font-medium text-brand-700 underline"
                to={`/reset-password?email=${encodeURIComponent(email)}&token=${encodeURIComponent(result.resetToken)}`}
              >
                Open the reset link →
              </Link>
            </Alert>
          )}
        </div>
      ) : (
        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label className="label" htmlFor="email">Email</label>
            <input id="email" type="email" required className="input" value={email} onChange={(e) => setEmail(e.target.value)} />
          </div>
          <button type="submit" className="btn-primary w-full" disabled={submitting}>
            {submitting ? 'Sending…' : 'Send reset link'}
          </button>
        </form>
      )}
    </AuthCard>
  );
}
