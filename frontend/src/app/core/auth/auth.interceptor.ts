import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

/** Endpoints that must never trigger a refresh (they are how a session is obtained or ended). */
const AUTH_ENDPOINTS = ['/auth/login', '/auth/register', '/auth/refresh', '/auth/logout'];

const withToken = (req: HttpRequest<unknown>, token: string) => req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });

/**
 * Attaches the bearer token to API calls. On a 401 it refreshes the session once and replays the request;
 * requests failing concurrently queue behind the same refresh (see AuthService.refresh). If the refresh
 * itself fails the user is signed out.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const isApiCall = req.url.startsWith(environment.apiUrl);
  const isAuthEndpoint = AUTH_ENDPOINTS.some((path) => req.url.startsWith(`${environment.apiUrl}${path}`));
  const token = auth.token;

  if (!isApiCall || isAuthEndpoint || !token) {
    return next(req);
  }

  return next(withToken(req, token)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }
      if (!auth.canRefresh) {
        auth.logout();
        return throwError(() => error);
      }

      return auth.refresh().pipe(
        catchError((refreshError: unknown) => {
          // The session is gone server-side (expired, revoked or reused): drop it locally and go to login.
          auth.clear();
          auth.logout();
          return throwError(() => refreshError);
        }),
        switchMap((freshToken) => next(withToken(req, freshToken))),
      );
    }),
  );
};
