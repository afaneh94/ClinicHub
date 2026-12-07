import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, ChangeDetectorRef, Component, computed, inject, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatChipsModule } from '@angular/material/chips';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { ClinicApi } from '../../core/api/clinic-api.service';
import { Notifier } from '../../core/http/notifier.service';
import { errorMessage } from '../../core/http/problem-details';
import { Doctor, Specialty, TimeSlot } from '../../core/models/api.models';
import { addDays, timeOf, toIsoDate, today } from '../../shared/date-utils';

/**
 * Booking flow: specialty -> doctor -> date -> slot -> confirm.
 * Each step is driven by signals; dependent data is loaded with rxResource so a new
 * selection automatically cancels/replaces the previous request.
 */
@Component({
  selector: 'app-book-appointment',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatStepperModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatChipsModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
  ],
  templateUrl: './book-appointment.component.html',
  styleUrl: './book-appointment.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookAppointmentComponent {
  private readonly api = inject(ClinicApi);
  private readonly notifier = inject(Notifier);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly stepper = viewChild.required(MatStepper);

  protected readonly minDate = today();
  protected readonly maxDate = addDays(today(), 90);
  protected readonly timeOf = timeOf;

  protected readonly specialty = signal<Specialty | null>(null);
  protected readonly doctor = signal<Doctor | null>(null);
  protected readonly date = signal<Date | null>(null);
  protected readonly slot = signal<TimeSlot | null>(null);
  protected readonly booking = signal(false);
  protected readonly bookingError = signal<string | null>(null);
  protected readonly joiningWaitlist = signal(false);
  /** Doctor/day pairs (e.g. "3@2026-12-08") the patient joined the waitlist for in this session. */
  private readonly waitlistedDays = signal<ReadonlySet<string>>(new Set());
  protected readonly waitlisted = computed(() => {
    const doctor = this.doctor();
    const date = this.date();
    return !!doctor && !!date && this.waitlistedDays().has(`${doctor.id}@${toIsoDate(date)}`);
  });

  protected readonly reason = new FormControl('', { nonNullable: true, validators: [Validators.maxLength(500)] });

  protected readonly specialties = rxResource({ loader: () => this.api.getSpecialties() });

  protected readonly doctors = rxResource({
    request: () => this.specialty()?.id,
    loader: ({ request: specialtyId }) => (specialtyId ? this.api.getDoctors(specialtyId) : of([])),
  });

  protected readonly slots = rxResource({
    request: () => {
      const doctor = this.doctor();
      const date = this.date();
      return doctor && date ? { doctorId: doctor.id, date: toIsoDate(date) } : undefined;
    },
    loader: ({ request }) => (request ? this.api.getSlots(request.doctorId, request.date) : of(null)),
  });

  protected readonly morningSlots = computed(() => (this.slots.value()?.slots ?? []).filter((s) => timeOf(s.start) < '12:00'));
  protected readonly afternoonSlots = computed(() => (this.slots.value()?.slots ?? []).filter((s) => timeOf(s.start) >= '12:00'));

  selectSpecialty(specialty: Specialty): void {
    this.specialty.set(specialty);
    this.doctor.set(null);
    this.slot.set(null);
    this.next();
  }

  selectDoctor(doctor: Doctor): void {
    this.doctor.set(doctor);
    this.slot.set(null);
    this.next();
  }

  selectDate(date: Date | null): void {
    this.date.set(date);
    this.slot.set(null);
  }

  selectSlot(slot: TimeSlot): void {
    this.slot.set(slot);
    this.bookingError.set(null);
  }

  joinWaitlist(): void {
    const doctor = this.doctor();
    const date = this.date();
    if (!doctor || !date) return;

    const isoDate = toIsoDate(date);
    this.joiningWaitlist.set(true);
    this.api.joinWaitlist(doctor.id, isoDate).subscribe({
      next: () => {
        this.waitlistedDays.update((days) => new Set(days).add(`${doctor.id}@${isoDate}`));
        this.notifier.success("You're on the waitlist - we'll notify you if a slot opens up");
        this.joiningWaitlist.set(false);
      },
      error: (err) => {
        this.notifier.error(err);
        this.joiningWaitlist.set(false);
      },
    });
  }

  confirm(): void {
    const doctor = this.doctor();
    const slot = this.slot();
    if (!doctor || !slot || this.reason.invalid) return;

    this.booking.set(true);
    this.bookingError.set(null);
    this.api.book(doctor.id, slot.start, this.reason.value.trim() || null).subscribe({
      next: () => {
        this.notifier.success('Appointment booked');
        this.router.navigate(['/patient/appointments']);
      },
      error: (err) => {
        // 409: someone else just took the slot - refresh the list so the user can pick again.
        this.bookingError.set(errorMessage(err));
        this.booking.set(false);
        this.slot.set(null);
        this.slots.reload();
      },
    });
  }

  next(): void {
    // Refresh the [completed] bindings first; a linear stepper refuses to advance past an incomplete step.
    this.cdr.detectChanges();
    this.stepper().next();
  }
}
