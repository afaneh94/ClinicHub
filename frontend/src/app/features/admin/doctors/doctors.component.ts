import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { filter } from 'rxjs';
import { ClinicApi } from '../../../core/api/clinic-api.service';
import { Notifier } from '../../../core/http/notifier.service';
import { Doctor } from '../../../core/models/api.models';
import { DoctorDialogComponent } from './doctor-dialog.component';

@Component({
  selector: 'app-doctors',
  imports: [MatCardModule, MatTableModule, MatButtonModule, MatIconModule, MatProgressBarModule, MatTooltipModule],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1>Doctors</h1>
          <p>Create doctor accounts; doctors manage their own working hours.</p>
        </div>
        <button mat-flat-button (click)="edit(null)"><mat-icon>person_add</mat-icon> New doctor</button>
      </div>
      <mat-card appearance="outlined">
        @if (doctors.isLoading()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <div class="table-scroll">
          <table mat-table [dataSource]="doctors.value() ?? []">
            <ng-container matColumnDef="name">
              <th mat-header-cell *matHeaderCellDef>Name</th>
              <td mat-cell *matCellDef="let d"><strong>{{ d.fullName }}</strong><div class="muted small">{{ d.email }}</div></td>
            </ng-container>
            <ng-container matColumnDef="specialty">
              <th mat-header-cell *matHeaderCellDef>Specialty</th>
              <td mat-cell *matCellDef="let d">{{ d.specialtyName }}</td>
            </ng-container>
            <ng-container matColumnDef="status">
              <th mat-header-cell *matHeaderCellDef>Status</th>
              <td mat-cell *matCellDef="let d">
                <span class="state" [class.inactive]="!d.isActive">
                  <mat-icon inline>{{ d.isActive ? 'check_circle' : 'pause_circle' }}</mat-icon>
                  {{ d.isActive ? 'Active' : 'Inactive' }}
                </span>
              </td>
            </ng-container>
            <ng-container matColumnDef="actions">
              <th mat-header-cell *matHeaderCellDef></th>
              <td mat-cell *matCellDef="let d" class="actions">
                <button mat-icon-button matTooltip="Edit" (click)="edit(d)" aria-label="Edit"><mat-icon>edit</mat-icon></button>
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="columns"></tr>
            <tr mat-row *matRowDef="let row; columns: columns"></tr>
          </table>
        </div>
      </mat-card>
    </div>
  `,
  styles: `
    .table-scroll { overflow-x: auto; }
    .small { font-size: 12px; }
    .actions { text-align: right; }
    .state { display: inline-flex; align-items: center; gap: 4px; color: #0b5d17; }
    .state.inactive { color: var(--mat-sys-on-surface-variant); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DoctorsComponent {
  private readonly api = inject(ClinicApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifier = inject(Notifier);

  protected readonly columns = ['name', 'specialty', 'status', 'actions'];
  protected readonly doctors = rxResource({ loader: () => this.api.getDoctors(null, true) });

  edit(doctor: Doctor | null): void {
    this.dialog
      .open(DoctorDialogComponent, { data: doctor })
      .afterClosed()
      .pipe(filter(Boolean))
      .subscribe(() => {
        this.notifier.success(doctor ? 'Doctor updated' : 'Doctor account created');
        this.doctors.reload();
      });
  }
}
