export type Role = 'Admin' | 'Doctor' | 'Patient';
export type AppointmentStatus = 'Scheduled' | 'Completed' | 'Cancelled' | 'NoShow';
export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export const DAYS_OF_WEEK: DayOfWeek[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];

/**
 * Date/time values from the API are clinic-local wall-clock strings without an offset,
 * e.g. "2026-12-08T09:30:00" (see README "Date and time handling").
 */
export type LocalDateTime = string;
/** "yyyy-MM-dd" */
export type IsoDate = string;
/** "HH:mm:ss" */
export type TimeOfDay = string;

export interface User {
  id: number;
  email: string;
  fullName: string;
  role: Role;
  doctorId: number | null;
}

export interface AuthResponse {
  accessToken: string;
  expiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: User;
}

export interface Specialty {
  id: number;
  name: string;
  description: string | null;
  doctorCount: number;
}

export interface Doctor {
  id: number;
  userId: number;
  fullName: string;
  email: string;
  specialtyId: number;
  specialtyName: string;
  bio: string | null;
  isActive: boolean;
}

export interface TimeSlot {
  start: LocalDateTime;
  end: LocalDateTime;
}

export interface SlotsResponse {
  doctorId: number;
  date: IsoDate;
  slots: TimeSlot[];
}

export interface Appointment {
  id: number;
  doctorId: number;
  doctorName: string;
  specialtyName: string;
  patientId: number;
  patientName: string;
  startTime: LocalDateTime;
  endTime: LocalDateTime;
  status: AppointmentStatus;
  reason: string | null;
  visitNotes: string | null;
  canCancel: boolean;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface AgendaResponse {
  date: IsoDate;
  appointments: Appointment[];
}

export interface AvailabilityWindow {
  dayOfWeek: DayOfWeek;
  startTime: TimeOfDay;
  endTime: TimeOfDay;
  slotMinutes: number;
}

export interface TimeOff {
  id: number;
  startDate: IsoDate;
  endDate: IsoDate;
  reason: string | null;
}

export interface DashboardStats {
  from: IsoDate;
  to: IsoDate;
  summary: {
    totalAppointments: number;
    scheduled: number;
    completed: number;
    cancelled: number;
    noShow: number;
    noShowRate: number;
    activeDoctors: number;
    patients: number;
    upcomingNext7Days: number;
  };
  perDay: { day: LocalDateTime; total: number; scheduled: number; completed: number; cancelled: number; noShow: number }[];
  busiestDoctors: {
    doctorId: number;
    doctorName: string;
    specialtyName: string;
    appointments: number;
    completed: number;
    noShow: number;
    noShowRate: number;
  }[];
}

/** RFC 7807 problem details as returned by the API. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

export type WaitlistStatus = 'Waiting' | 'Notified' | 'Removed';

export interface WaitlistEntry {
  id: number;
  doctorId: number;
  doctorName: string;
  date: IsoDate;
  status: WaitlistStatus;
  createdAtUtc: string;
}

export interface AppNotification {
  id: number;
  title: string;
  message: string;
  createdAtUtc: string;
  isRead: boolean;
}

export interface NotificationsResponse {
  unreadCount: number;
  items: AppNotification[];
}

export interface AuditLogEntry {
  id: number;
  occurredAtUtc: string;
  userId: number | null;
  userName: string | null;
  userRole: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  details: string | null;
  correlationId: string | null;
}
