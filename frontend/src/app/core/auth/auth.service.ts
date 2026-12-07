import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, map, shareReplay, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, Role, User } from '../models/api.models';

const STORAGE_KEY = 'clinichub.session';

interface Session {
  accessToken: string;
  expiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: User;
}

export interface RegisterRequest {
  email: string;
  password: string;
  fullName: string;
  phoneNumber?: string | null;
}

/** API timestamps are UTC but serialized without a "Z"; parse them as UTC explicitly. */
export function parseUtc(value: string): number {
  return Date.parse(value.endsWith('Z') ? value : `${value}Z`);
}

/**
 * Holds the current session in a signal and persists it to localStorage.
 * Access tokens are short-lived (15 min); {@link refresh} exchanges the single-use refresh token for a
 * new pair. Concurrent callers share one in-flight refresh, because a second use of the same refresh
 * token would be treated by the API as token theft and revoke the whole session.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly session = signal<Session | null>(this.restore());
  private refreshInFlight: Observable<string> | null = null;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly isAuthenticated = computed(() => this.session() !== null);
  readonly role = computed(() => this.user()?.role ?? null);

  get token(): string | null {
    return this.session()?.accessToken ?? null;
  }

  login(email: string, password: string): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${environment.apiUrl}/auth/login`, { email, password })
      .pipe(tap((response) => this.store(response)));
  }

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${environment.apiUrl}/auth/register`, request)
      .pipe(tap((response) => this.store(response)));
  }

  /** Returns a fresh access token. Callers arriving while a refresh is running share its result. */
  refresh(): Observable<string> {
    const refreshToken = this.session()?.refreshToken;
    if (!refreshToken) {
      throw new Error('No refresh token available.');
    }

    this.refreshInFlight ??= this.http
      .post<AuthResponse>(`${environment.apiUrl}/auth/refresh`, { refreshToken })
      .pipe(
        tap((response) => this.store(response)),
        map((response) => response.accessToken),
        finalize(() => (this.refreshInFlight = null)),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    return this.refreshInFlight;
  }

  get canRefresh(): boolean {
    const session = this.session();
    return session !== null && parseUtc(session.refreshTokenExpiresAtUtc) > Date.now();
  }

  /** Clears the local session and revokes the refresh token on the server (best effort). */
  logout(redirect = true): void {
    const refreshToken = this.session()?.refreshToken;
    if (refreshToken) {
      this.http.post(`${environment.apiUrl}/auth/logout`, { refreshToken }).subscribe({ error: () => undefined });
    }
    this.clear();
    if (redirect) {
      this.router.navigate(['/login']);
    }
  }

  /** Drops the session without calling the API (e.g. the refresh token was rejected). */
  clear(): void {
    localStorage.removeItem(STORAGE_KEY);
    this.session.set(null);
  }

  hasRole(...roles: Role[]): boolean {
    const role = this.role();
    return role !== null && roles.includes(role);
  }

  /** Landing page for the signed-in user's role. */
  homeUrl(): string {
    switch (this.role()) {
      case 'Admin':
        return '/admin';
      case 'Doctor':
        return '/doctor';
      case 'Patient':
        return '/patient';
      default:
        return '/login';
    }
  }

  private store(response: AuthResponse): void {
    const session: Session = {
      accessToken: response.accessToken,
      expiresAtUtc: response.expiresAtUtc,
      refreshToken: response.refreshToken,
      refreshTokenExpiresAtUtc: response.refreshTokenExpiresAtUtc,
      user: response.user,
    };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this.session.set(session);
  }

  private restore(): Session | null {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) return null;
      const session = JSON.parse(raw) as Session;
      // An expired access token is fine: the interceptor refreshes it on the first 401.
      return session.refreshTokenExpiresAtUtc && parseUtc(session.refreshTokenExpiresAtUtc) > Date.now() ? session : null;
    } catch {
      return null;
    }
  }
}
