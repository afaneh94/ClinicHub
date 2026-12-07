import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { CARDIOLOGY, DR_SAMI, slot } from '../../../testing/test-data';
import { ClinicApi } from '../../core/api/clinic-api.service';
import { Notifier } from '../../core/http/notifier.service';
import { Appointment, SlotsResponse, WaitlistEntry } from '../../core/models/api.models';
import { addDays, toIsoDate, today } from '../../shared/date-utils';
import { BookAppointmentComponent } from './book-appointment.component';

describe('BookAppointmentComponent', () => {
  const tomorrow = addDays(today(), 1);
  const day = toIsoDate(tomorrow);
  const freeSlots: SlotsResponse = {
    doctorId: DR_SAMI.id,
    date: day,
    slots: [slot(`${day}T09:00:00`, `${day}T09:30:00`), slot(`${day}T14:00:00`, `${day}T14:30:00`)],
  };

  let fixture: ComponentFixture<BookAppointmentComponent>;
  let api: jasmine.SpyObj<ClinicApi>;
  let notifier: jasmine.SpyObj<Notifier>;
  let router: Router;

  beforeEach(() => {
    api = jasmine.createSpyObj<ClinicApi>('ClinicApi', ['getSpecialties', 'getDoctors', 'getSlots', 'book', 'joinWaitlist']);
    api.getSpecialties.and.returnValue(of([CARDIOLOGY]));
    api.getDoctors.and.returnValue(of([DR_SAMI]));
    api.getSlots.and.returnValue(of(freeSlots));
    notifier = jasmine.createSpyObj<Notifier>('Notifier', ['success', 'error']);

    TestBed.configureTestingModule({
      imports: [BookAppointmentComponent],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideNativeDateAdapter(),
        { provide: ClinicApi, useValue: api },
        { provide: Notifier, useValue: notifier },
      ],
    });
    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(BookAppointmentComponent);
  });

  /** Resources load asynchronously: render, let them resolve, render again. */
  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const buttonWithText = (text: string) =>
    Array.from(el().querySelectorAll<HTMLButtonElement>('button')).find((b) => b.textContent?.includes(text));

  async function pickDoctorAndDay(): Promise<void> {
    await settle();
    el().querySelector<HTMLButtonElement>('button.tile')?.click(); // specialty
    await settle();
    const doctorTile = Array.from(el().querySelectorAll<HTMLButtonElement>('button.tile')).find((b) =>
      b.textContent?.includes(DR_SAMI.fullName),
    );
    doctorTile?.click();
    fixture.componentInstance.selectDate(tomorrow);
    await settle();
  }

  it('lists specialties, then only the doctors of the chosen specialty', async () => {
    await settle();
    expect(el().textContent).toContain('Cardiology');

    el().querySelector<HTMLButtonElement>('button.tile')?.click();
    await settle();

    expect(api.getDoctors).toHaveBeenCalledWith(CARDIOLOGY.id);
    expect(el().textContent).toContain(DR_SAMI.fullName);
  });

  it('disables specialties without doctors', async () => {
    api.getSpecialties.and.returnValue(of([{ ...CARDIOLOGY, doctorCount: 0 }]));
    await settle();

    expect(el().querySelector<HTMLButtonElement>('button.tile')?.disabled).toBeTrue();
  });

  it('groups free slots into morning and afternoon for the chosen day', async () => {
    await pickDoctorAndDay();

    expect(api.getSlots).toHaveBeenCalledWith(DR_SAMI.id, day);
    const text = el().textContent ?? '';
    expect(text).toContain('Morning');
    expect(text).toContain('Afternoon');
    expect(text).toContain('09:00');
    expect(text).toContain('14:00');
  });

  it('books the selected slot and goes to My appointments', async () => {
    api.book.and.returnValue(of({} as Appointment));
    await pickDoctorAndDay();

    const chip = Array.from(el().querySelectorAll<HTMLElement>('mat-chip-option')).find((c) => c.textContent?.includes('09:00'));
    chip?.click();
    await settle();
    buttonWithText('Continue')?.click();
    await settle();

    fixture.nativeElement.querySelector('textarea').value = 'Follow-up on blood pressure';
    fixture.nativeElement.querySelector('textarea').dispatchEvent(new Event('input'));
    buttonWithText('Confirm booking')?.click();

    expect(api.book).toHaveBeenCalledWith(DR_SAMI.id, `${day}T09:00:00`, 'Follow-up on blood pressure');
    expect(router.navigate).toHaveBeenCalledWith(['/patient/appointments']);
  });

  it('shows the conflict and reloads the slots when someone else took the slot', async () => {
    api.book.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 409, error: { title: 'Conflict', detail: 'That time slot was just booked.' } })),
    );
    await pickDoctorAndDay();
    const slotCalls = api.getSlots.calls.count();

    const chip = el().querySelector<HTMLElement>('mat-chip-option');
    chip?.click();
    await settle();
    buttonWithText('Continue')?.click();
    await settle();
    buttonWithText('Confirm booking')?.click();
    await settle();

    expect(el().querySelector('[role="alert"]')?.textContent).toContain('That time slot was just booked.');
    expect(api.getSlots.calls.count()).toBeGreaterThan(slotCalls);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('offers the waitlist when the day is fully booked', async () => {
    api.getSlots.and.returnValue(of({ ...freeSlots, slots: [] }));
    api.joinWaitlist.and.returnValue(of({} as WaitlistEntry));
    await pickDoctorAndDay();

    buttonWithText('Notify me')?.click();
    await settle();

    expect(api.joinWaitlist).toHaveBeenCalledWith(DR_SAMI.id, day);
    expect(notifier.success).toHaveBeenCalled();
    expect(el().textContent).toContain('You are on the waitlist for this day.');
    expect(buttonWithText('Notify me')).toBeUndefined();
  });
});
