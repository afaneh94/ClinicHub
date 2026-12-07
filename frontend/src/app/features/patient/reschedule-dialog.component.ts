import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { of } from 'rxjs';
import { ClinicApi } from '../../core/api/clinic-api.service';
import { errorMessage } from '../../core/http/problem-details';
import { Appointment, TimeSlot } from '../../core/models/api.models';
import { addDays, fromIsoDate, timeOf, toIsoDate, today } from '../../shared/date-utils';

/**
 * Lets a patient pick a new free slot with the same doctor. The API moves the appointment atomically
 * (new slot booked + old one cancelled in one transaction), so the dialog only closes on success.
 */
@Component({
  selector: 'app-reschedule-dialog',
  imports: [DatePipe, MatDialogModule, MatButtonModule, MatChipsModule, MatDatepickerModule, MatProgressBarModule],
  template: `
    <h2 mat-dialog-title>Reschedule appointment</h2>
    <mat-dialog-content>
      <p class="muted">
        Currently {{ appointment.startTime | date: 'EEEE d MMMM' }} at {{ timeOf(appointment.startTime) }} with
        {{ appointment.doctorName }}. Pick a new time with the same doctor.
      </p>
      <div class="layout">
        <mat-calendar [selected]="date()" [minDate]="minDate" [maxDate]="maxDate" (selectedChange)="selectDate($event)" />
        <div class="slots">
          @if (slots.isLoading()) {
            <mat-progress-bar mode="indeterminate" />
          } @else if ((slots.value()?.slots ?? []).length === 0) {
            <p class="muted">No free slots on this day.</p>
          } @else {
            <mat-chip-listbox aria-label="Free slots">
              @for (s of slots.value()?.slots ?? []; track s.start) {
                <mat-chip-option [selected]="slot()?.start === s.start" (click)="slot.set(s)">{{ timeOf(s.start) }}</mat-chip-option>
              }
            </mat-chip-listbox>
          }
          @if (error()) {
            <p class="error" role="alert">{{ error() }}</p>
          }
        </div>
      </div>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close [disabled]="saving()">Keep current time</button>
      <button mat-flat-button type="button" (click)="confirm()" [disabled]="!slot() || saving()">Move appointment</button>
    </mat-dialog-actions>
  `,
  styles: `
    .layout { display: grid; grid-template-columns: minmax(260px, 300px) 1fr; gap: 16px; align-items: start; }
    .slots { min-width: 200px; }
    .error { color: var(--mat-sys-error); }
    @media (max-width: 640px) { .layout { grid-template-columns: 1fr; } }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RescheduleDialogComponent {
  protected readonly appointment = inject<Appointment>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<RescheduleDialogComponent, Appointment>);
  private readonly api = inject(ClinicApi);

  protected readonly timeOf = timeOf;
  protected readonly minDate = today();
  protected readonly maxDate = addDays(today(), 90);
  protected readonly date = signal<Date>(fromIsoDate(this.appointment.startTime.substring(0, 10)));
  protected readonly slot = signal<TimeSlot | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly slots = rxResource({
    request: () => toIsoDate(this.date()),
    loader: ({ request: date }) => (date ? this.api.getSlots(this.appointment.doctorId, date) : of(null)),
  });

  selectDate(date: Date | null): void {
    if (date) {
      this.date.set(date);
      this.slot.set(null);
    }
  }

  confirm(): void {
    const slot = this.slot();
    if (!slot) return;
    this.saving.set(true);
    this.error.set(null);
    this.api.reschedule(this.appointment.id, slot.start).subscribe({
      next: (moved) => this.dialogRef.close(moved),
      error: (err) => {
        this.error.set(errorMessage(err));
        this.saving.set(false);
        this.slot.set(null);
        this.slots.reload();
      },
    });
  }
}
