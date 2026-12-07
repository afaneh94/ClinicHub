import { Routes } from '@angular/router';

export const PATIENT_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'book' },
  {
    path: 'book',
    loadComponent: () => import('./book-appointment.component').then((m) => m.BookAppointmentComponent),
    title: 'Book appointment · ClinicHub',
  },
  {
    path: 'appointments',
    loadComponent: () => import('./my-appointments.component').then((m) => m.MyAppointmentsComponent),
    title: 'My appointments · ClinicHub',
  },
];
