import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, Role, User } from '../models/api.models';

const STORAGE_KEY = 'clinichub.session';

interface Session {
  accessToken: string;
  expiresAtUtc: string;
  user: User;
}

export interface RegisterRequest {
  email: string;
  password: string;
  fullName: string;
  phoneNumber?: string | null;
}

/** Holds the current session in a signal and persists it to localStorage. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly session = signal<Session | null>(this.restore());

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

  logout(redirect = true): void {
    localStorage.removeItem(STORAGE_KEY);
    this.session.set(null);
    if (redirect) {
      this.router.navigate(['/login']);
    }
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
    const session: Session = { accessToken: response.accessToken, expiresAtUtc: response.expiresAtUtc, user: response.user };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this.session.set(session);
  }

  private restore(): Session | null {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) return null;
      const session = JSON.parse(raw) as Session;
      // expiresAtUtc is serialized without a "Z"; treat it as UTC explicitly.
      const expires = Date.parse(session.expiresAtUtc.endsWith('Z') ? session.expiresAtUtc : `${session.expiresAtUtc}Z`);
      return expires > Date.now() ? session : null;
    } catch {
      return null;
    }
  }
}
