import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { authResponse, SESSION_STORAGE_KEY, storeSession } from '../../../testing/test-data';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let http: HttpTestingController;

  function createService(): AuthService {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(AuthService);
  }

  beforeEach(() => localStorage.clear());
  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  it('stores the session on login and exposes the user and role', () => {
    const auth = createService();

    auth.login('layla@example.test', 'secret').subscribe();
    const req = http.expectOne(`${environment.apiUrl}/auth/login`);
    expect(req.request.body).toEqual({ email: 'layla@example.test', password: 'secret' });
    req.flush(authResponse('Patient'));

    expect(auth.isAuthenticated()).toBeTrue();
    expect(auth.role()).toBe('Patient');
    expect(auth.token).toBe('access-1');
    expect(auth.homeUrl()).toBe('/patient');
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toContain('refresh-1');
  });

  it('restores a persisted session but ignores one whose refresh token has expired', () => {
    storeSession('Doctor');
    expect(createService().role()).toBe('Doctor');

    TestBed.resetTestingModule();
    storeSession('Doctor', { refreshTokenExpiresAtUtc: '2020-01-01T00:00:00' });
    expect(createService().isAuthenticated()).toBeFalse();
  });

  it('shares one refresh request between concurrent callers', () => {
    storeSession();
    const auth = createService();
    const tokens: string[] = [];

    auth.refresh().subscribe((t) => tokens.push(t));
    auth.refresh().subscribe((t) => tokens.push(t));

    // A second POST with the same single-use token would be reported as reuse and revoke the session.
    const req = http.expectOne(`${environment.apiUrl}/auth/refresh`);
    expect(req.request.body).toEqual({ refreshToken: 'refresh-1' });
    req.flush(authResponse('Patient', { accessToken: 'access-2', refreshToken: 'refresh-2' }));

    expect(tokens).toEqual(['access-2', 'access-2']);
    expect(auth.token).toBe('access-2');

    // Once settled, the next refresh uses the rotated token.
    auth.refresh().subscribe();
    expect(http.expectOne(`${environment.apiUrl}/auth/refresh`).request.body).toEqual({ refreshToken: 'refresh-2' });
  });

  it('revokes the refresh token on logout and returns to the login page', () => {
    storeSession();
    const auth = createService();
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    auth.logout();

    const req = http.expectOne(`${environment.apiUrl}/auth/logout`);
    expect(req.request.body).toEqual({ refreshToken: 'refresh-1' });
    req.flush(null);
    expect(auth.isAuthenticated()).toBeFalse();
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });
});
