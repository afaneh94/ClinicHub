import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { authResponse } from '../../../testing/test-data';
import { AuthService } from '../../core/auth/auth.service';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  let auth: jasmine.SpyObj<AuthService>;
  let router: Router;

  beforeEach(() => {
    auth = jasmine.createSpyObj<AuthService>('AuthService', ['login', 'homeUrl']);
    auth.homeUrl.and.returnValue('/patient');
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [provideRouter([]), provideNoopAnimations(), { provide: AuthService, useValue: auth }],
    });
    router = TestBed.inject(Router);
    spyOn(router, 'navigateByUrl').and.resolveTo(true);
    spyOn(router, 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();
  });

  const el = () => fixture.nativeElement as HTMLElement;
  const fill = (selector: string, value: string) => {
    const input = el().querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const submit = () => {
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  it('does not call the API while the form is invalid', () => {
    fill('input[type=email]', 'not-an-email');
    submit();

    expect(auth.login).not.toHaveBeenCalled();
  });

  it('signs in and navigates to the role home page', () => {
    auth.login.and.returnValue(of(authResponse('Patient')));
    fill('input[type=email]', 'layla@example.test');
    fill('input[autocomplete=current-password]', 'Patient123!');
    submit();

    expect(auth.login).toHaveBeenCalledWith('layla@example.test', 'Patient123!');
    const navigated = [...(router.navigateByUrl as jasmine.Spy).calls.allArgs(), ...(router.navigate as jasmine.Spy).calls.allArgs()];
    expect(JSON.stringify(navigated)).toContain('/patient');
  });

  it('shows the API error message', () => {
    auth.login.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 401, error: { title: 'Unauthorized', detail: 'Invalid email or password.' } })),
    );
    fill('input[type=email]', 'layla@example.test');
    fill('input[autocomplete=current-password]', 'wrong');
    submit();

    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Invalid email or password.');
  });
});
