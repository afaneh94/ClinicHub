import { AuthResponse, Doctor, Role, Specialty, TimeSlot } from '../app/core/models/api.models';

/** Must match the key AuthService persists the session under. */
export const SESSION_STORAGE_KEY = 'clinichub.session';

const inOneWeek = () => new Date(Date.now() + 7 * 24 * 3600 * 1000).toISOString();

export function authResponse(role: Role = 'Patient', overrides: Partial<AuthResponse> = {}): AuthResponse {
  return {
    accessToken: 'access-1',
    expiresAtUtc: new Date(Date.now() + 15 * 60 * 1000).toISOString(),
    refreshToken: 'refresh-1',
    refreshTokenExpiresAtUtc: inOneWeek(),
    user: { id: 1, email: 'layla@example.test', fullName: 'Layla Haddad', role, doctorId: role === 'Doctor' ? 1 : null },
    ...overrides,
  };
}

/** Seeds localStorage so a freshly created AuthService starts signed in. */
export function storeSession(role: Role = 'Patient', overrides: Partial<AuthResponse> = {}): void {
  const { accessToken, expiresAtUtc, refreshToken, refreshTokenExpiresAtUtc, user } = authResponse(role, overrides);
  localStorage.setItem(
    SESSION_STORAGE_KEY,
    JSON.stringify({ accessToken, expiresAtUtc, refreshToken, refreshTokenExpiresAtUtc, user }),
  );
}

export const CARDIOLOGY: Specialty = { id: 1, name: 'Cardiology', description: 'Heart and circulation', doctorCount: 1 };

export const DR_SAMI: Doctor = {
  id: 7,
  userId: 20,
  fullName: 'Dr. Sami Khalil',
  email: 'sami.khalil@example.test',
  specialtyId: 1,
  specialtyName: 'Cardiology',
  bio: 'Preventive cardiology',
  isActive: true,
};

export const slot = (start: string, end: string): TimeSlot => ({ start, end });
