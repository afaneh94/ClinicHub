import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatListModule } from '@angular/material/list';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ClinicApi } from '../../core/api/clinic-api.service';
import { Notifier } from '../../core/http/notifier.service';
import { AvailabilityWindow, DAYS_OF_WEEK, DayOfWeek } from '../../core/models/api.models';
import { toIsoDate, today } from '../../shared/date-utils';

type WindowForm = FormGroup<{
  dayOfWeek: FormControl<DayOfWeek>;
  startTime: FormControl<string>;
  endTime: FormControl<string>;
  slotMinutes: FormControl<number>;
}>;

/** Group-level validator: end after start and room for at least one slot. */
function windowValidator(control: AbstractControl): ValidationErrors | null {
  const { startTime, endTime, slotMinutes } = control.value as { startTime: string; endTime: string; slotMinutes: number };
  if (!startTime || !endTime) return null;
  const minutes = (t: string) => Number(t.slice(0, 2)) * 60 + Number(t.slice(3, 5));
  const length = minutes(endTime) - minutes(startTime);
  if (length <= 0) return { endBeforeStart: true };
  if (slotMinutes && length < slotMinutes) return { tooShort: true };
  return null;
}

@Component({
  selector: 'app-schedule',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatDatepickerModule,
    MatListModule,
    MatProgressBarModule,
    MatTooltipModule,
  ],
  templateUrl: './schedule.component.html',
  styleUrl: './schedule.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScheduleComponent {
  private readonly api = inject(ClinicApi);
  private readonly notifier = inject(Notifier);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly days = DAYS_OF_WEEK;
  protected readonly slotLengths = [10, 15, 20, 30, 45, 60];
  protected readonly minDate = today();
  protected readonly saving = signal(false);

  protected readonly windows = new FormArray<WindowForm>([]);

  protected readonly timeOffForm = this.fb.group({
    startDate: this.fb.control<Date | null>(null, Validators.required),
    endDate: this.fb.control<Date | null>(null, Validators.required),
    reason: ['', Validators.maxLength(200)],
  });

  protected readonly loading = signal(true);
  protected readonly timeOff = rxResource({ loader: () => this.api.getTimeOff() });

  constructor() {
    this.api.getAvailability().subscribe({
      next: (windows) => {
        this.resetWindows(windows);
        this.loading.set(false);
      },
      error: (err) => {
        this.notifier.error(err);
        this.loading.set(false);
      },
    });
  }

  addWindow(day: DayOfWeek = 'Monday'): void {
    this.windows.push(this.createWindow({ dayOfWeek: day, startTime: '09:00:00', endTime: '13:00:00', slotMinutes: 30 }));
    this.windows.markAsDirty();
  }

  removeWindow(index: number): void {
    this.windows.removeAt(index);
    this.windows.markAsDirty();
  }

  saveAvailability(): void {
    if (this.windows.invalid) {
      this.windows.markAllAsTouched();
      return;
    }
    const payload: AvailabilityWindow[] = this.windows.getRawValue().map((w) => ({
      ...w,
      startTime: normalizeTime(w.startTime),
      endTime: normalizeTime(w.endTime),
    }));
    this.saving.set(true);
    this.api.setAvailability(payload).subscribe({
      next: (saved) => {
        this.resetWindows(saved);
        this.notifier.success('Weekly schedule saved');
        this.saving.set(false);
      },
      error: (err) => {
        this.notifier.error(err);
        this.saving.set(false);
      },
    });
  }

  addTimeOff(): void {
    if (this.timeOffForm.invalid) {
      this.timeOffForm.markAllAsTouched();
      return;
    }
    const { startDate, endDate, reason } = this.timeOffForm.getRawValue();
    if (!startDate || !endDate) return;
    this.api.addTimeOff(toIsoDate(startDate), toIsoDate(endDate), reason.trim() || null).subscribe({
      next: (result) => {
        const warning = result.existingAppointments
          ? ` Note: ${result.existingAppointments} existing appointment(s) fall in this period.`
          : '';
        this.notifier.success(`Time off added.${warning}`);
        this.timeOffForm.reset();
        this.timeOff.reload();
      },
      error: (err) => this.notifier.error(err),
    });
  }

  removeTimeOff(id: number): void {
    this.api.removeTimeOff(id).subscribe({
      next: () => this.timeOff.reload(),
      error: (err) => this.notifier.error(err),
    });
  }

  private resetWindows(windows: AvailabilityWindow[]): void {
    this.windows.clear();
    windows.forEach((w) => this.windows.push(this.createWindow(w)));
    this.windows.markAsPristine();
  }

  private createWindow(w: AvailabilityWindow): WindowForm {
    return this.fb.group(
      {
        dayOfWeek: this.fb.control<DayOfWeek>(w.dayOfWeek, Validators.required),
        startTime: [w.startTime.slice(0, 5), Validators.required],
        endTime: [w.endTime.slice(0, 5), Validators.required],
        slotMinutes: [w.slotMinutes, [Validators.required, Validators.min(5), Validators.max(240)]],
      },
      { validators: windowValidator },
    );
  }
}

/** "09:00" -> "09:00:00" */
function normalizeTime(value: string): string {
  return value.length === 5 ? `${value}:00` : value;
}
