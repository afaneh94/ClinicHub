import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { filter, switchMap } from 'rxjs';
import { ClinicApi } from '../../core/api/clinic-api.service';
import { Notifier } from '../../core/http/notifier.service';
import { Appointment } from '../../core/models/api.models';
import { addDays, timeOf, toIsoDate, today } from '../../shared/date-utils';
import { StatusChipComponent } from '../../shared/status-chip.component';
import { OutcomeDialogComponent, OutcomeResult } from './outcome-dialog.component';

@Component({
  selector: 'app-agenda',
  imports: [
    DatePipe,
    FormsModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    StatusChipComponent,
  ],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1>Daily agenda</h1>
          <p>{{ date() | date: 'fullDate' }}</p>
        </div>
        <div class="nav">
          <button mat-icon-button (click)="shift(-1)" aria-label="Previous day"><mat-icon>chevron_left</mat-icon></button>
          <button mat-stroked-button (click)="date.set(today())">Today</button>
          <button mat-icon-button (click)="shift(1)" aria-label="Next day"><mat-icon>chevron_right</mat-icon></button>
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="picker">
            <mat-label>Date</mat-label>
            <input matInput [matDatepicker]="picker" [ngModel]="date()" (ngModelChange)="$event && date.set($event)" />
            <mat-datepicker-toggle matIconSuffix [for]="picker" />
            <mat-datepicker #picker />
          </mat-form-field>
        </div>
      </div>

      <div class="summary">
        <span><strong>{{ counts().total }}</strong> appointments</span>
        <span><strong>{{ counts().scheduled }}</strong> scheduled</span>
        <span><strong>{{ counts().completed }}</strong> completed</span>
        <span><strong>{{ counts().noShow }}</strong> no-show</span>
      </div>

      @if (agenda.isLoading()) {
        <mat-progress-bar mode="indeterminate" />
      }

      <mat-card appearance="outlined">
        @for (a of agenda.value()?.appointments ?? []; track a.id) {
          <div class="row" [class.cancelled]="a.status === 'Cancelled'">
            <div class="time">{{ timeOf(a.startTime) }}<span class="muted">{{ timeOf(a.endTime) }}</span></div>
            <div class="details">
              <div class="patient">{{ a.patientName }}</div>
              <div class="muted">{{ a.reason || 'No reason given' }}</div>
              @if (a.visitNotes) {
                <div class="notes"><mat-icon inline>description</mat-icon> {{ a.visitNotes }}</div>
              }
            </div>
            <app-status-chip [status]="a.status" />
            @if (a.status !== 'Cancelled') {
              <button mat-stroked-button [disabled]="!hasStarted(a)" (click)="recordOutcome(a)">
                {{ a.status === 'Scheduled' ? 'Record outcome' : 'Edit' }}
              </button>
            }
          </div>
        } @empty {
          @if (!agenda.isLoading()) {
            <div class="empty-state"><mat-icon>free_cancellation</mat-icon><p>No appointments on this day.</p></div>
          }
        }
      </mat-card>
    </div>
  `,
  styles: `
    .nav { display: flex; align-items: center; gap: 4px; }
    .picker { width: 170px; margin-left: 8px; }
    .summary { display: flex; gap: 24px; flex-wrap: wrap; margin-bottom: 12px; color: var(--mat-sys-on-surface-variant); }
    .row { display: flex; align-items: center; gap: 16px; padding: 12px 16px; flex-wrap: wrap;
           border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .row:last-child { border-bottom: none; }
    .row.cancelled { opacity: 0.6; }
    .time { display: flex; flex-direction: column; width: 56px; font-weight: 500; font-variant-numeric: tabular-nums; }
    .time span { font-size: 12px; font-weight: 400; }
    .details { flex: 1; min-width: 200px; }
    .patient { font-weight: 500; }
    .notes { font-size: 13px; margin-top: 4px; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgendaComponent {
  private readonly api = inject(ClinicApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifier = inject(Notifier);

  protected readonly timeOf = timeOf;
  protected readonly today = today;
  protected readonly date = signal(today());

  protected readonly agenda = rxResource({
    request: () => toIsoDate(this.date()),
    loader: ({ request }) => this.api.getAgenda(request),
  });

  protected readonly counts = computed(() => {
    const items = this.agenda.value()?.appointments ?? [];
    const count = (status: Appointment['status']) => items.filter((a) => a.status === status).length;
    return {
      total: items.filter((a) => a.status !== 'Cancelled').length,
      scheduled: count('Scheduled'),
      completed: count('Completed'),
      noShow: count('NoShow'),
    };
  });

  shift(days: number): void {
    this.date.update((d) => addDays(d, days));
  }

  /** Outcomes can only be recorded once the visit has started (the API enforces the same rule). */
  hasStarted(appointment: Appointment): boolean {
    return new Date(appointment.startTime).getTime() <= Date.now();
  }

  recordOutcome(appointment: Appointment): void {
    this.dialog
      .open<OutcomeDialogComponent, Appointment, OutcomeResult>(OutcomeDialogComponent, { data: appointment })
      .afterClosed()
      .pipe(
        filter((result): result is OutcomeResult => !!result),
        switchMap((result) => this.api.recordOutcome(appointment.id, result.status, result.visitNotes)),
      )
      .subscribe({
        next: () => {
          this.notifier.success('Outcome saved');
          this.agenda.reload();
        },
        error: (err) => this.notifier.error(err),
      });
  }
}
