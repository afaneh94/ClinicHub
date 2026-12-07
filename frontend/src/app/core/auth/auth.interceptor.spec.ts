import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { authResponse, storeSession } from '../../../testing/test-data';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('authInterceptor', () => {
  const api = environment.apiUrl;
  let http: HttpClient;
  let backend: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    localStorage.clear();
    storeSession();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
  });

  afterEach(() => {
    backend.verify();
    localStorage.clear();
  });

  const unauthorized = { status: 401, statusText: 'Unauthorized' };

  it('adds the bearer token to API calls only', () => {
    http.get(`${api}/specialties`).subscribe();
    http.get('https://cdn.example.test/logo.svg').subscribe();

    expect(backend.expectOne(`${api}/specialties`).request.headers.get('Authorization')).toBe('Bearer access-1');
    expect(backend.expectOne('https://cdn.example.test/logo.svg').request.headers.has('Authorization')).toBeFalse();
  });

  it('refreshes once on 401 and replays every request that failed meanwhile', () => {
    const results: unknown[] = [];
    http.get(`${api}/appointments/mine`).subscribe((r) => results.push(r));
    http.get(`${api}/notifications`).subscribe((r) => results.push(r));

    backend.expectOne(`${api}/appointments/mine`).flush(null, unauthorized);
    backend.expectOne(`${api}/notifications`).flush(null, unauthorized);

    backend
      .expectOne(`${api}/auth/refresh`)
      .flush(authResponse('Patient', { accessToken: 'access-2', refreshToken: 'refresh-2' }));

    const replays = [backend.expectOne(`${api}/appointments/mine`), backend.expectOne(`${api}/notifications`)];
    for (const replay of replays) {
      expect(replay.request.headers.get('Authorization')).toBe('Bearer access-2');
    }
    replays[0]?.flush(['appointment']);
    replays[1]?.flush({ unreadCount: 0, items: [] });

    expect(results.length).toBe(2);
  });

  it('signs the user out when the refresh token is rejected', () => {
    let failure: unknown;
    http.get(`${api}/appointments/mine`).subscribe({ error: (e: unknown) => (failure = e) });

    backend.expectOne(`${api}/appointments/mine`).flush(null, unauthorized);
    backend.expectOne(`${api}/auth/refresh`).flush({ title: 'Unauthorized' }, unauthorized);

    expect(failure).toEqual(jasmine.any(HttpErrorResponse));
    expect(auth.isAuthenticated()).toBeFalse();
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/login']);
  });

  it('does not try to refresh when the auth endpoints themselves return 401', () => {
    http.post(`${api}/auth/login`, {}).subscribe({ error: () => undefined });

    const login = backend.expectOne(`${api}/auth/login`);
    expect(login.request.headers.has('Authorization')).toBeFalse();
    login.flush(null, unauthorized);

    backend.expectNone(`${api}/auth/refresh`);
  });

  it('passes other errors through untouched', () => {
    let status = 0;
    http.get(`${api}/appointments/42`).subscribe({ error: (e: HttpErrorResponse) => (status = e.status) });

    backend.expectOne(`${api}/appointments/42`).flush(null, { status: 403, statusText: 'Forbidden' });

    expect(status).toBe(403);
    expect(auth.isAuthenticated()).toBeTrue();
  });
});
