import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { AuditQuery, ClinicApi } from '../../../core/api/clinic-api.service';
import { parseUtc } from '../../../shared/date-utils';

/** Mirrors the backend AuditActions constants. */
const AUDIT_ACTIONS = [
  'Appointment.Booked',
  'Appointment.Cancelled',
  'Appointment.Rescheduled',
  'Appointment.OutcomeRecorded',
  'VisitNotes.Viewed',
  'Auth.RefreshTokenReuseDetected',
] as const;

@Component({
  selector: 'app-audit-log',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatCardModule,
    MatTableModule,
    MatPaginatorModule,
    MatFormFieldModule,
    MatSelectModule,
    MatProgressBarModule,
    MatTooltipModule,
  ],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1>Audit log</h1>
          <p>Who did what to which record - including every time visit notes were opened.</p>
        </div>
      </div>

      <div class="filters">
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Action</mat-label>
          <mat-select [formControl]="action" (selectionChange)="applyAction()">
            <mat-option [value]="null">All actions</mat-option>
            @for (a of actions; track a) {
              <mat-option [value]="a">{{ a }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
      </div>

      <mat-card appearance="outlined">
        @if (result.isLoading()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <div class="table-scroll">
          <table mat-table [dataSource]="result.value()?.items ?? []">
            <ng-container matColumnDef="when">
              <th mat-header-cell *matHeaderCellDef>When</th>
              <td mat-cell *matCellDef="let e">{{ toLocal(e.occurredAtUtc) | date: 'd MMM y, HH:mm:ss' }}</td>
            </ng-container>
            <ng-container matColumnDef="user">
              <th mat-header-cell *matHeaderCellDef>User</th>
              <td mat-cell *matCellDef="let e">
                {{ e.userName ?? 'System' }}
                @if (e.userRole) {
                  <div class="muted small">{{ e.userRole }}</div>
                }
              </td>
            </ng-container>
            <ng-container matColumnDef="action">
              <th mat-header-cell *matHeaderCellDef>Action</th>
              <td mat-cell *matCellDef="let e"><code>{{ e.action }}</code></td>
            </ng-container>
            <ng-container matColumnDef="entity">
              <th mat-header-cell *matHeaderCellDef>Record</th>
              <td mat-cell *matCellDef="let e">{{ e.entityType }} #{{ e.entityId }}</td>
            </ng-container>
            <ng-container matColumnDef="details">
              <th mat-header-cell *matHeaderCellDef>Details</th>
              <td mat-cell *matCellDef="let e" class="muted" [matTooltip]="e.correlationId ? 'Correlation ID: ' + e.correlationId : ''">
                {{ e.details }}
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="columns"></tr>
            <tr mat-row *matRowDef="let row; columns: columns"></tr>
            <tr class="mat-row" *matNoDataRow>
              <td class="mat-cell empty" [attr.colspan]="columns.length">No audit entries yet.</td>
            </tr>
          </table>
        </div>
        <mat-paginator
          [length]="result.value()?.totalCount ?? 0"
          [pageIndex]="query().page - 1"
          [pageSize]="query().pageSize"
          [pageSizeOptions]="[25, 50, 100]"
          (page)="onPage($event)"
        />
      </mat-card>
    </div>
  `,
  styles: `
    .filters { display: flex; gap: 8px; margin-bottom: 16px; }
    .filters mat-form-field { min-width: 280px; }
    .table-scroll { overflow-x: auto; }
    .small { font-size: 12px; }
    code { font-size: 12px; }
    .empty { padding: 24px; text-align: center; color: var(--mat-sys-on-surface-variant); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuditLogComponent {
  private readonly api = inject(ClinicApi);

  protected readonly actions = AUDIT_ACTIONS;
  protected readonly columns = ['when', 'user', 'action', 'entity', 'details'];
  protected readonly action = new FormControl<string | null>(null);

  protected readonly query = signal<AuditQuery>({ page: 1, pageSize: 25 });
  protected readonly result = rxResource({
    request: () => this.query(),
    loader: ({ request }) => this.api.getAuditLog(request),
  });

  protected readonly toLocal = parseUtc;

  applyAction(): void {
    this.query.update((q) => ({ ...q, action: this.action.value, page: 1 }));
  }

  onPage(event: PageEvent): void {
    this.query.update((q) => ({ ...q, page: event.pageIndex + 1, pageSize: event.pageSize }));
  }
}
