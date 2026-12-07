# ClinicHub – Angular frontend

Angular 19 (standalone components, signals, `rxResource`) + Angular Material 19.

```bash
npm install
npm start          # ng serve on http://localhost:4203 (expects the API on http://localhost:5103)
npm run build      # production build into dist/
```

The API base URL lives in `src/environments/environment.ts` (`environment.production.ts` uses a same-origin `/api`).

## Structure

```
src/app
├── core/
│   ├── api/clinic-api.service.ts   typed HTTP client, one method per endpoint
│   ├── auth/                       AuthService (signals + localStorage), JWT interceptor, role guards
│   ├── http/                       ProblemDetails -> message helper, snackbar notifier
│   └── models/api.models.ts        DTO interfaces shared by all features
├── layout/shell.component.*        toolbar + responsive sidenav with role-specific navigation
├── shared/                         status chip, confirm dialog, date helpers
└── features/                       one lazily loaded route area per role
    ├── auth/                       login, patient registration
    ├── patient/                    booking stepper, my appointments
    ├── doctor/                     daily agenda + outcome dialog, weekly schedule & time off
    └── admin/                      dashboard (HTML/CSS chart), appointments, doctors, specialties
```

See the [root README](../README.md) for the full picture.
