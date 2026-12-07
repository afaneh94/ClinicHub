# ClinicHub – Angular frontend

Angular 19 (standalone components, signals, `rxResource`) + Angular Material 19.

```bash
npm install
npm start          # ng serve on http://localhost:4203 (expects the API on http://localhost:5103)
npm run lint       # ESLint (angular-eslint, typescript-eslint strict, template a11y rules)
npm test           # Karma + Jasmine in Chrome, watch mode
npm run test:ci    # single headless run with coverage (coverage/frontend/lcov.info)
npm run build      # production build into dist/
npm run e2e        # Playwright end-to-end tests (see below)
```

The API base URL lives in `src/environments/environment.ts` (`http://localhost:5103/api/v1`);
`environment.production.ts` uses a same-origin `/api/v1`, which the nginx image proxies to the API.

## Structure

```
src/app
├── core/
│   ├── api/clinic-api.service.ts   typed HTTP client, one method per endpoint
│   ├── auth/                       AuthService (signals + localStorage, refresh-token rotation),
│   │                               interceptor (refresh on 401, concurrent requests queue), role guards
│   ├── http/                       ProblemDetails -> message helper, snackbar notifier
│   └── models/api.models.ts        DTO interfaces shared by all features
├── layout/                         shell (toolbar + responsive sidenav), notifications bell
├── shared/                         status chip, confirm dialog, date helpers
└── features/                       one lazily loaded route area per role
    ├── auth/                       login, patient registration
    ├── patient/                    booking stepper (+ waitlist), my appointments, reschedule dialog
    ├── doctor/                     daily agenda + outcome dialog, weekly schedule & time off
    └── admin/                      dashboard, appointments, doctors, specialties, audit log
src/testing/                        shared test fixtures for unit specs
e2e/                                Playwright specs
```

## Tests

**Unit tests** (`*.spec.ts` next to the code, Karma + ChromeHeadless):

```bash
npm test -- --watch=false --browsers=ChromeHeadless
```

They cover the auth service (shared in-flight refresh), the interceptor (refresh once, replay queued
requests, sign out on a rejected refresh token), guards, the API client, and the booking stepper,
notifications bell and login form with a stubbed `ClinicApi`.

**End-to-end** (`e2e/patient-booking.spec.ts`): a new patient registers, books the first free slot,
reschedules it and cancels it. It needs the real stack running and uses the locally installed Google Chrome
(`channel: 'chrome'` in `playwright.config.ts`):

```bash
# terminal 1 - API with the seeded demo database
cd ../backend/src/ClinicHub.Api && dotnet run --launch-profile http
# terminal 2 - the app
npm start
# terminal 3
npm run e2e                     # E2E_BASE_URL overrides http://localhost:4203
```

Each run registers its own `@example.test` patient, so it can be repeated against the demo database.

See the [root README](../README.md) for the full picture.
