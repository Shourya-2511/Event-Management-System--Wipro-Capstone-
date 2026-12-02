import { useEffect, useState } from 'react';
import { authApi } from '../api/endpoints';
import { useAuth } from '../context/AuthContext';
import { Alert, PageHeader } from '../components/ui';
import { ROLE_LABELS } from '../utils/constants';
import { errorMessage } from '../utils/format';

export default function Profile() {
  const { user, updateUser } = useAuth();
  const [profile, setProfile] = useState({ fullName: user.fullName, phoneNumber: user.phoneNumber ?? '' });
  const [passwords, setPasswords] = useState({ currentPassword: '', newPassword: '', confirm: '' });
  const [profileMsg, setProfileMsg] = useState({ type: 'success', text: '' });
  const [passwordMsg, setPasswordMsg] = useState({ type: 'success', text: '' });
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    authApi
      .me()
      .then((me) => setProfile({ fullName: me.fullName, phoneNumber: me.phoneNumber ?? '' }))
      .catch(() => {});
  }, []);

  const saveProfile = async (e) => {
    e.preventDefault();
    setSaving(true);
    try {
      const updated = await authApi.updateProfile({ fullName: profile.fullName, phoneNumber: profile.phoneNumber || null });
      updateUser(updated);
      setProfileMsg({ type: 'success', text: 'Profile updated.' });
    } catch (err) {
      setProfileMsg({ type: 'error', text: errorMessage(err) });
    } finally {
      setSaving(false);
    }
  };

  const changePassword = async (e) => {
    e.preventDefault();
    if (passwords.newPassword !== passwords.confirm) {
      setPasswordMsg({ type: 'error', text: 'New passwords do not match.' });
      return;
    }
    setSaving(true);
    try {
      await authApi.changePassword({ currentPassword: passwords.currentPassword, newPassword: passwords.newPassword });
      setPasswords({ currentPassword: '', newPassword: '', confirm: '' });
      setPasswordMsg({ type: 'success', text: 'Password changed.' });
    } catch (err) {
      setPasswordMsg({ type: 'error', text: errorMessage(err) });
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="mx-auto max-w-2xl">
      <PageHeader title="Your profile" subtitle={`${user.email} · ${ROLE_LABELS[user.role] ?? user.role}`} />

      <form onSubmit={saveProfile} className="card mb-6 space-y-4 p-6">
        <h2 className="font-semibold text-slate-900">Personal details</h2>
        <Alert type={profileMsg.type} onClose={() => setProfileMsg({ ...profileMsg, text: '' })}>{profileMsg.text}</Alert>
        <div>
          <label className="label" htmlFor="fullName">Full name</label>
          <input id="fullName" className="input" required minLength={2} value={profile.fullName} onChange={(e) => setProfile({ ...profile, fullName: e.target.value })} />
        </div>
        <div>
          <label className="label" htmlFor="phone">Phone</label>
          <input id="phone" type="tel" className="input" value={profile.phoneNumber} onChange={(e) => setProfile({ ...profile, phoneNumber: e.target.value })} />
        </div>
        <div className="flex justify-end">
          <button type="submit" className="btn-primary" disabled={saving}>
            Save
          </button>
        </div>
      </form>

      <form onSubmit={changePassword} className="card space-y-4 p-6">
        <h2 className="font-semibold text-slate-900">Change password</h2>
        <Alert type={passwordMsg.type} onClose={() => setPasswordMsg({ ...passwordMsg, text: '' })}>{passwordMsg.text}</Alert>
        <div>
          <label className="label" htmlFor="current">Current password</label>
          <input id="current" type="password" className="input" required value={passwords.currentPassword} onChange={(e) => setPasswords({ ...passwords, currentPassword: e.target.value })} />
        </div>
        <div className="grid gap-4 sm:grid-cols-2">
          <div>
            <label className="label" htmlFor="new">New password</label>
            <input id="new" type="password" className="input" required minLength={8} value={passwords.newPassword} onChange={(e) => setPasswords({ ...passwords, newPassword: e.target.value })} />
          </div>
          <div>
            <label className="label" htmlFor="confirm">Confirm</label>
            <input id="confirm" type="password" className="input" required value={passwords.confirm} onChange={(e) => setPasswords({ ...passwords, confirm: e.target.value })} />
          </div>
        </div>
        <div className="flex justify-end">
          <button type="submit" className="btn-secondary" disabled={saving}>
            Update password
          </button>
        </div>
      </form>
    </div>
  );
}
