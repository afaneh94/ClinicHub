import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CanMatchFn, provideRouter, Route, Router, UrlSegment, UrlTree } from '@angular/router';
import { storeSession } from '../../../testing/test-data';
import { Role } from '../models/api.models';
import { anonymousGuard, homeRedirectGuard, roleGuard } from './auth.guards';

describe('auth guards', () => {
  function run(guard: CanMatchFn, signedInAs: Role | null): boolean | string {
    localStorage.clear();
    if (signedInAs) storeSession(signedInAs);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });

    const result = TestBed.runInInjectionContext(() => guard({} as Route, [] as UrlSegment[]));
    return result instanceof UrlTree ? TestBed.inject(Router).serializeUrl(result) : (result as boolean);
  }

  afterEach(() => localStorage.clear());

  it('roleGuard sends anonymous users to login', () => {
    expect(run(roleGuard('Admin'), null)).toBe('/login');
  });

  it('roleGuard sends users with another role to their own home page', () => {
    expect(run(roleGuard('Admin'), 'Patient')).toBe('/patient');
  });

  it('roleGuard lets matching roles through', () => {
    expect(run(roleGuard('Doctor', 'Admin'), 'Doctor')).toBeTrue();
  });

  it('anonymousGuard keeps signed-in users away from login', () => {
    expect(run(anonymousGuard, null)).toBeTrue();
    TestBed.resetTestingModule();
    expect(run(anonymousGuard, 'Admin')).toBe('/admin');
  });

  it('homeRedirectGuard routes by role', () => {
    expect(run(homeRedirectGuard, 'Doctor')).toBe('/doctor');
  });
});
