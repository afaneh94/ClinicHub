import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { filter, switchMap } from 'rxjs';
import { ClinicApi } from '../../core/api/clinic-api.service';
import { Notifier } from '../../core/http/notifier.service';
import { Appointment } from '../../core/models/api.models';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../shared/confirm-dialog.component';
import { timeOf } from '../../shared/date-utils';
import { StatusChipComponent } from '../../shared/status-chip.component';

@Component({
  selector: 'app-my-appointments',
  imports: [
    DatePipe,
    RouterLink,
    MatTabsModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatTooltipModule,
    StatusChipComponent,
  ],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1>My appointments</h1>
          <p>Upcoming visits can be cancelled online until 2 hours before they start.</p>
        </div>
        <a mat-flat-button routerLink="/patient/book"><mat-icon>add</mat-icon> Book appointment</a>
      </div>

      <mat-tab-group (selectedIndexChange)="scope.set($event === 0 ? 'Upcoming' : 'Past')" mat-stretch-tabs="false">
        <mat-tab label="Upcoming" />
        <mat-tab label="Past" />
      </mat-tab-group>

      @if (appointments.isLoading()) {
        <mat-progress-bar mode="indeterminate" />
      }

      <div class="list">
        @for (a of appointments.value() ?? []; track a.id) {
          <mat-card appearance="outlined" class="item" [class.cancelled]="a.status === 'Cancelled'">
            <div class="when">
              <span class="day">{{ a.startTime | date: 'd' }}</span>
              <span class="month">{{ a.startTime | date: 'MMM' }}</span>
            </div>
            <div class="details">
              <div class="title">{{ a.doctorName }} <span class="muted">· {{ a.specialtyName }}</span></div>
              <div class="muted">{{ a.startTime | date: 'EEEE' }}, {{ timeOf(a.startTime) }} – {{ timeOf(a.endTime) }}</div>
              @if (a.reason) {
                <div class="muted small">Reason: {{ a.reason }}</div>
              }
              @if (a.visitNotes) {
                <div class="small">Visit notes: {{ a.visitNotes }}</div>
              }
            </div>
            <app-status-chip [status]="a.status" />
            @if (scope() === 'Upcoming' && a.status === 'Scheduled') {
              <span [matTooltip]="a.canCancel ? '' : 'Less than 2 hours before start - please call the clinic'">
                <button mat-stroked-button [disabled]="!a.canCancel || cancellingId() === a.id" (click)="cancel(a)">Cancel</button>
              </span>
            }
          </mat-card>
        } @empty {
          @if (!appointments.isLoading()) {
            <div class="empty-state">
              <mat-icon>event_available</mat-icon>
              <p>No {{ scope() === 'Upcoming' ? 'upcoming' : 'past' }} appointments.</p>
            </div>
          }
        }
      </div>
    </div>
  `,
  styles: `
    .list { display: flex; flex-direction: column; gap: 12px; margin-top: 16px; }
    .item { display: flex; flex-direction: row; align-items: center; gap: 16px; padding: 12px 16px; flex-wrap: wrap; }
    .item.cancelled { opacity: 0.7; }
    .when { display: flex; flex-direction: column; align-items: center; min-width: 52px; padding: 6px; border-radius: 8px;
            background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .day { font-size: 22px; font-weight: 500; line-height: 1; }
    .month { font-size: 12px; text-transform: uppercase; }
    .details { flex: 1; min-width: 200px; }
    .title { font-weight: 500; }
    .small { font-size: 13px; margin-top: 2px; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyAppointmentsComponent {
  private readonly api = inject(ClinicApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifier = inject(Notifier);

  protected readonly timeOf = timeOf;
  protected readonly scope = signal<'Upcoming' | 'Past'>('Upcoming');
  protected readonly cancellingId = signal<number | null>(null);

  protected readonly appointments = rxResource({
    request: () => this.scope(),
    loader: ({ request: scope }) => this.api.getMyAppointments(scope),
  });

  cancel(appointment: Appointment): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        data: {
          title: 'Cancel appointment?',
          message: `Your appointment with ${appointment.doctorName} will be cancelled and the slot released.`,
          confirmText: 'Cancel appointment',
        },
      })
      .afterClosed()
      .pipe(
        filter(Boolean),
        switchMap(() => {
          this.cancellingId.set(appointment.id);
          return this.api.cancel(appointment.id);
        }),
      )
      .subscribe({
        next: () => {
          this.notifier.success('Appointment cancelled');
          this.cancellingId.set(null);
          this.appointments.reload();
        },
        error: (err) => {
          this.notifier.error(err);
          this.cancellingId.set(null);
          this.appointments.reload();
        },
      });
  }
}
