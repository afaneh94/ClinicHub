import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { filter, switchMap } from 'rxjs';
import { AppointmentQuery, ClinicApi } from '../../../core/api/clinic-api.service';
import { Notifier } from '../../../core/http/notifier.service';
import { Appointment, AppointmentStatus } from '../../../core/models/api.models';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../../shared/confirm-dialog.component';
import { timeOf, toIsoDate } from '../../../shared/date-utils';
import { StatusChipComponent } from '../../../shared/status-chip.component';

@Component({
  selector: 'app-admin-appointments',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatCardModule,
    MatTableModule,
    MatPaginatorModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatDatepickerModule,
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
          <h1>Appointments</h1>
          <p>All bookings across the clinic.</p>
        </div>
      </div>

      <form class="filters" [formGroup]="filters" (ngSubmit)="apply()">
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Date range</mat-label>
          <mat-date-range-input [rangePicker]="picker">
            <input matStartDate formControlName="from" placeholder="From" />
            <input matEndDate formControlName="to" placeholder="To" />
          </mat-date-range-input>
          <mat-datepicker-toggle matIconSuffix [for]="picker" />
          <mat-date-range-picker #picker />
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Doctor</mat-label>
          <mat-select formControlName="doctorId">
            <mat-option [value]="null">All doctors</mat-option>
            @for (d of doctors() ?? []; track d.id) {
              <mat-option [value]="d.id">{{ d.fullName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Status</mat-label>
          <mat-select formControlName="status">
            <mat-option [value]="null">Any status</mat-option>
            @for (s of statuses; track s) {
              <mat-option [value]="s">{{ s }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <button mat-flat-button type="submit">Filter</button>
        <button mat-button type="button" (click)="clear()">Clear</button>
      </form>

      <mat-card appearance="outlined">
        @if (result.isLoading()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <div class="table-scroll">
          <table mat-table [dataSource]="result.value()?.items ?? []">
            <ng-container matColumnDef="when">
              <th mat-header-cell *matHeaderCellDef>When</th>
              <td mat-cell *matCellDef="let a">{{ a.startTime | date: 'EEE d MMM y' }}, {{ timeOf(a.startTime) }}</td>
            </ng-container>
            <ng-container matColumnDef="patient">
              <th mat-header-cell *matHeaderCellDef>Patient</th>
              <td mat-cell *matCellDef="let a">{{ a.patientName }}</td>
            </ng-container>
            <ng-container matColumnDef="doctor">
              <th mat-header-cell *matHeaderCellDef>Doctor</th>
              <td mat-cell *matCellDef="let a">{{ a.doctorName }}<div class="muted small">{{ a.specialtyName }}</div></td>
            </ng-container>
            <ng-container matColumnDef="reason">
              <th mat-header-cell *matHeaderCellDef>Reason</th>
              <td mat-cell *matCellDef="let a" class="muted">{{ a.reason }}</td>
            </ng-container>
            <ng-container matColumnDef="status">
              <th mat-header-cell *matHeaderCellDef>Status</th>
              <td mat-cell *matCellDef="let a"><app-status-chip [status]="a.status" /></td>
            </ng-container>
            <ng-container matColumnDef="actions">
              <th mat-header-cell *matHeaderCellDef></th>
              <td mat-cell *matCellDef="let a">
                @if (a.status === 'Scheduled' && isFuture(a)) {
                  <button mat-icon-button matTooltip="Cancel appointment" (click)="cancel(a)" aria-label="Cancel appointment">
                    <mat-icon>event_busy</mat-icon>
                  </button>
                }
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="columns"></tr>
            <tr mat-row *matRowDef="let row; columns: columns"></tr>
            <tr class="mat-row" *matNoDataRow>
              <td class="mat-cell empty" [attr.colspan]="columns.length">No appointments match the filters.</td>
            </tr>
          </table>
        </div>
        <mat-paginator
          [length]="result.value()?.totalCount ?? 0"
          [pageIndex]="query().page - 1"
          [pageSize]="query().pageSize"
          [pageSizeOptions]="[10, 20, 50]"
          (page)="onPage($event)"
        />
      </mat-card>
    </div>
  `,
  styles: `
    .filters { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; margin-bottom: 16px; }
    .table-scroll { overflow-x: auto; }
    .small { font-size: 12px; }
    .empty { padding: 24px; text-align: center; color: var(--mat-sys-on-surface-variant); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminAppointmentsComponent {
  private readonly api = inject(ClinicApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifier = inject(Notifier);

  protected readonly timeOf = timeOf;
  protected readonly columns = ['when', 'patient', 'doctor', 'reason', 'status', 'actions'];
  protected readonly statuses: AppointmentStatus[] = ['Scheduled', 'Completed', 'Cancelled', 'NoShow'];
  protected readonly doctors = toSignal(this.api.getDoctors(null, true));

  protected readonly filters = inject(FormBuilder).group({
    from: [null as Date | null],
    to: [null as Date | null],
    doctorId: [null as number | null],
    status: [null as AppointmentStatus | null],
  });

  protected readonly query = signal<AppointmentQuery>({ page: 1, pageSize: 20 });
  protected readonly result = rxResource({
    request: () => this.query(),
    loader: ({ request }) => this.api.listAppointments(request),
  });

  apply(): void {
    const { from, to, doctorId, status } = this.filters.getRawValue();
    this.query.set({
      from: from ? toIsoDate(from) : null,
      to: to ? toIsoDate(to) : null,
      doctorId,
      status,
      page: 1,
      pageSize: this.query().pageSize,
    });
  }

  clear(): void {
    this.filters.reset();
    this.apply();
  }

  onPage(event: PageEvent): void {
    this.query.update((q) => ({ ...q, page: event.pageIndex + 1, pageSize: event.pageSize }));
  }

  isFuture(a: Appointment): boolean {
    return new Date(a.startTime).getTime() > Date.now();
  }

  cancel(a: Appointment): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        data: {
          title: 'Cancel appointment?',
          message: `${a.patientName} with ${a.doctorName}. Admins may cancel inside the 2-hour patient cut-off.`,
          confirmText: 'Cancel appointment',
        },
      })
      .afterClosed()
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.cancel(a.id)),
      )
      .subscribe({
        next: () => {
          this.notifier.success('Appointment cancelled');
          this.result.reload();
        },
        error: (err) => this.notifier.error(err),
      });
  }
}
