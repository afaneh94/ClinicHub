import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AgendaResponse,
  Appointment,
  AuditLogEntry,
  AppointmentStatus,
  AvailabilityWindow,
  DashboardStats,
  Doctor,
  IsoDate,
  LocalDateTime,
  NotificationsResponse,
  PagedResult,
  SlotsResponse,
  Specialty,
  TimeOff,
  WaitlistEntry,
} from '../models/api.models';

export interface SpecialtyRequest {
  name: string;
  description: string | null;
}

export interface CreateDoctorRequest {
  email: string;
  password: string;
  fullName: string;
  specialtyId: number;
  bio: string | null;
}

export interface UpdateDoctorRequest {
  fullName: string;
  specialtyId: number;
  bio: string | null;
  isActive: boolean;
}

export interface AuditQuery {
  action?: string | null;
  page: number;
  pageSize: number;
}

export interface AppointmentQuery {
  from?: IsoDate | null;
  to?: IsoDate | null;
  doctorId?: number | null;
  status?: AppointmentStatus | null;
  page: number;
  pageSize: number;
}

function toParams(values: object): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(values)) {
    if (value !== null && value !== undefined && value !== '') {
      params = params.set(key, String(value));
    }
  }
  return params;
}

/** Typed client for the ClinicHub REST API, one method per endpoint. */
@Injectable({ providedIn: 'root' })
export class ClinicApi {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiUrl;

  // Specialties
  getSpecialties(): Observable<Specialty[]> {
    return this.http.get<Specialty[]>(`${this.base}/specialties`);
  }
  createSpecialty(request: SpecialtyRequest): Observable<Specialty> {
    return this.http.post<Specialty>(`${this.base}/specialties`, request);
  }
  updateSpecialty(id: number, request: SpecialtyRequest): Observable<Specialty> {
    return this.http.put<Specialty>(`${this.base}/specialties/${id}`, request);
  }
  deleteSpecialty(id: number): Observable<unknown> {
    return this.http.delete<null>(`${this.base}/specialties/${id}`);
  }

  // Doctors
  getDoctors(specialtyId?: number | null, includeInactive = false): Observable<Doctor[]> {
    return this.http.get<Doctor[]>(`${this.base}/doctors`, { params: toParams({ specialtyId, includeInactive }) });
  }
  createDoctor(request: CreateDoctorRequest): Observable<Doctor> {
    return this.http.post<Doctor>(`${this.base}/doctors`, request);
  }
  updateDoctor(id: number, request: UpdateDoctorRequest): Observable<Doctor> {
    return this.http.put<Doctor>(`${this.base}/doctors/${id}`, request);
  }
  getSlots(doctorId: number, date: IsoDate): Observable<SlotsResponse> {
    return this.http.get<SlotsResponse>(`${this.base}/doctors/${doctorId}/slots`, { params: { date } });
  }

  // Appointments
  book(doctorId: number, startTime: LocalDateTime, reason: string | null): Observable<Appointment> {
    return this.http.post<Appointment>(`${this.base}/appointments`, { doctorId, startTime, reason });
  }
  getMyAppointments(scope: 'Upcoming' | 'Past'): Observable<Appointment[]> {
    return this.http.get<Appointment[]>(`${this.base}/appointments/mine`, { params: { scope } });
  }
  cancel(id: number): Observable<unknown> {
    return this.http.post<null>(`${this.base}/appointments/${id}/cancel`, {});
  }
  reschedule(id: number, startTime: LocalDateTime): Observable<Appointment> {
    return this.http.post<Appointment>(`${this.base}/appointments/${id}/reschedule`, { startTime });
  }
  getAgenda(date: IsoDate): Observable<AgendaResponse> {
    return this.http.get<AgendaResponse>(`${this.base}/appointments/agenda`, { params: { date } });
  }
  recordOutcome(id: number, status: 'Completed' | 'NoShow', visitNotes: string | null): Observable<Appointment> {
    return this.http.patch<Appointment>(`${this.base}/appointments/${id}/outcome`, { status, visitNotes });
  }
  listAppointments(query: AppointmentQuery): Observable<PagedResult<Appointment>> {
    return this.http.get<PagedResult<Appointment>>(`${this.base}/appointments`, { params: toParams(query) });
  }

  // Doctor schedule
  getAvailability(): Observable<AvailabilityWindow[]> {
    return this.http.get<AvailabilityWindow[]>(`${this.base}/schedule/availability`);
  }
  setAvailability(windows: AvailabilityWindow[]): Observable<AvailabilityWindow[]> {
    return this.http.put<AvailabilityWindow[]>(`${this.base}/schedule/availability`, { windows });
  }
  getTimeOff(): Observable<TimeOff[]> {
    return this.http.get<TimeOff[]>(`${this.base}/schedule/time-off`);
  }
  addTimeOff(startDate: IsoDate, endDate: IsoDate, reason: string | null): Observable<{ timeOff: TimeOff; existingAppointments: number }> {
    return this.http.post<{ timeOff: TimeOff; existingAppointments: number }>(`${this.base}/schedule/time-off`, {
      startDate,
      endDate,
      reason,
    });
  }
  removeTimeOff(id: number): Observable<unknown> {
    return this.http.delete<null>(`${this.base}/schedule/time-off/${id}`);
  }

  // Waitlist
  joinWaitlist(doctorId: number, date: IsoDate): Observable<WaitlistEntry> {
    return this.http.post<WaitlistEntry>(`${this.base}/waitlist`, { doctorId, date });
  }
  getMyWaitlist(): Observable<WaitlistEntry[]> {
    return this.http.get<WaitlistEntry[]>(`${this.base}/waitlist/mine`);
  }
  leaveWaitlist(id: number): Observable<unknown> {
    return this.http.delete<null>(`${this.base}/waitlist/${id}`);
  }

  // Notifications
  getNotifications(): Observable<NotificationsResponse> {
    return this.http.get<NotificationsResponse>(`${this.base}/notifications`);
  }
  markAllNotificationsRead(): Observable<unknown> {
    return this.http.post<null>(`${this.base}/notifications/read-all`, {});
  }

  // Audit (admin)
  getAuditLog(query: AuditQuery): Observable<PagedResult<AuditLogEntry>> {
    return this.http.get<PagedResult<AuditLogEntry>>(`${this.base}/audit`, { params: toParams(query) });
  }

  // Dashboard
  getDashboardStats(from?: IsoDate | null, to?: IsoDate | null): Observable<DashboardStats> {
    return this.http.get<DashboardStats>(`${this.base}/dashboard/stats`, { params: toParams({ from, to }) });
  }
}
