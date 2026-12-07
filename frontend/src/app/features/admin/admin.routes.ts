import { Routes } from '@angular/router';

export const ADMIN_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    loadComponent: () => import('./dashboard/dashboard.component').then((m) => m.DashboardComponent),
    title: 'Dashboard · ClinicHub',
  },
  {
    path: 'appointments',
    loadComponent: () => import('./appointments/admin-appointments.component').then((m) => m.AdminAppointmentsComponent),
    title: 'Appointments · ClinicHub',
  },
  {
    path: 'doctors',
    loadComponent: () => import('./doctors/doctors.component').then((m) => m.DoctorsComponent),
    title: 'Doctors · ClinicHub',
  },
  {
    path: 'specialties',
    loadComponent: () => import('./specialties/specialties.component').then((m) => m.SpecialtiesComponent),
    title: 'Specialties · ClinicHub',
  },
];
