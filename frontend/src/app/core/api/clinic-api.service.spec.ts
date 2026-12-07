import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { ClinicApi } from './clinic-api.service';

describe('ClinicApi', () => {
  const api = environment.apiUrl;
  let client: ClinicApi;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    client = TestBed.inject(ClinicApi);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('targets the versioned API', () => {
    expect(api).toMatch(/\/api\/v1$/);
  });

  it('omits empty filters from list queries', () => {
    client.listAppointments({ from: '2026-12-01', to: null, doctorId: 3, status: null, page: 2, pageSize: 20 }).subscribe();

    const req = backend.expectOne((r) => r.url === `${api}/appointments`);
    expect(req.request.params.keys().sort()).toEqual(['doctorId', 'from', 'page', 'pageSize']);
    expect(req.request.params.get('doctorId')).toBe('3');
    req.flush({ items: [], page: 2, pageSize: 20, totalCount: 0 });
  });

  it('posts a reschedule with the new clinic-local start time', () => {
    client.reschedule(42, '2026-12-09T10:30:00').subscribe();

    const req = backend.expectOne(`${api}/appointments/42/reschedule`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ startTime: '2026-12-09T10:30:00' });
    req.flush({});
  });

  it('joins the waitlist for a doctor and day', () => {
    client.joinWaitlist(7, '2026-12-09').subscribe();

    const req = backend.expectOne(`${api}/waitlist`);
    expect(req.request.body).toEqual({ doctorId: 7, date: '2026-12-09' });
    req.flush({});
  });
});
