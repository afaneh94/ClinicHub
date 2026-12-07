import { Routes } from '@angular/router';

export const DOCTOR_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'agenda' },
  {
    path: 'agenda',
    loadComponent: () => import('./agenda.component').then((m) => m.AgendaComponent),
    title: 'Agenda · ClinicHub',
  },
  {
    path: 'schedule',
    loadComponent: () => import('./schedule.component').then((m) => m.ScheduleComponent),
    title: 'My schedule · ClinicHub',
  },
];
