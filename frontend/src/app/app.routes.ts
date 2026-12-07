import { Routes } from '@angular/router';
import { anonymousGuard, homeRedirectGuard, roleGuard } from './core/auth/auth.guards';
import { ShellComponent } from './layout/shell.component';

export const routes: Routes = [
  {
    path: 'login',
    canMatch: [anonymousGuard],
    loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent),
    title: 'Sign in · ClinicHub',
  },
  {
    path: 'register',
    canMatch: [anonymousGuard],
    loadComponent: () => import('./features/auth/register.component').then((m) => m.RegisterComponent),
    title: 'Create account · ClinicHub',
  },
  {
    path: '',
    component: ShellComponent,
    children: [
      // Each role area is a lazily loaded chunk, only matched for users with that role.
      {
        path: 'patient',
        canMatch: [roleGuard('Patient')],
        loadChildren: () => import('./features/patient/patient.routes').then((m) => m.PATIENT_ROUTES),
      },
      {
        path: 'doctor',
        canMatch: [roleGuard('Doctor')],
        loadChildren: () => import('./features/doctor/doctor.routes').then((m) => m.DOCTOR_ROUTES),
      },
      {
        path: 'admin',
        canMatch: [roleGuard('Admin')],
        loadChildren: () => import('./features/admin/admin.routes').then((m) => m.ADMIN_ROUTES),
      },
      { path: '', pathMatch: 'full', canMatch: [homeRedirectGuard], children: [] },
    ],
  },
  { path: '**', redirectTo: '' },
];
