import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { filter, switchMap } from 'rxjs';
import { ClinicApi } from '../../../core/api/clinic-api.service';
import { Notifier } from '../../../core/http/notifier.service';
import { Specialty } from '../../../core/models/api.models';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../../shared/confirm-dialog.component';
import { SpecialtyDialogComponent } from './specialty-dialog.component';

@Component({
  selector: 'app-specialties',
  imports: [MatCardModule, MatTableModule, MatButtonModule, MatIconModule, MatProgressBarModule, MatTooltipModule],
  template: `
    <div class="page">
      <div class="page-header">
        <div>
          <h1>Specialties</h1>
          <p>Patients browse doctors by specialty.</p>
        </div>
        <button mat-flat-button (click)="edit(null)"><mat-icon>add</mat-icon> New specialty</button>
      </div>
      <mat-card appearance="outlined">
        @if (specialties.isLoading()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <table mat-table [dataSource]="specialties.value() ?? []">
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>Name</th>
            <td mat-cell *matCellDef="let s"><strong>{{ s.name }}</strong></td>
          </ng-container>
          <ng-container matColumnDef="description">
            <th mat-header-cell *matHeaderCellDef>Description</th>
            <td mat-cell *matCellDef="let s" class="muted">{{ s.description }}</td>
          </ng-container>
          <ng-container matColumnDef="doctors">
            <th mat-header-cell *matHeaderCellDef>Active doctors</th>
            <td mat-cell *matCellDef="let s">{{ s.doctorCount }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let s" class="actions">
              <button mat-icon-button matTooltip="Edit" (click)="edit(s)" aria-label="Edit"><mat-icon>edit</mat-icon></button>
              <button mat-icon-button matTooltip="Delete" (click)="remove(s)" aria-label="Delete"><mat-icon>delete</mat-icon></button>
            </td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="columns"></tr>
          <tr mat-row *matRowDef="let row; columns: columns"></tr>
        </table>
      </mat-card>
    </div>
  `,
  styles: `.actions { text-align: right; white-space: nowrap; }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpecialtiesComponent {
  private readonly api = inject(ClinicApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifier = inject(Notifier);

  protected readonly columns = ['name', 'description', 'doctors', 'actions'];
  protected readonly specialties = rxResource({ loader: () => this.api.getSpecialties() });

  edit(specialty: Specialty | null): void {
    this.dialog
      .open(SpecialtyDialogComponent, { data: specialty })
      .afterClosed()
      .pipe(filter(Boolean))
      .subscribe(() => {
        this.notifier.success('Specialty saved');
        this.specialties.reload();
      });
  }

  remove(specialty: Specialty): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        data: { title: `Delete ${specialty.name}?`, message: 'Specialties with doctors cannot be deleted.', confirmText: 'Delete' },
      })
      .afterClosed()
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.deleteSpecialty(specialty.id)),
      )
      .subscribe({
        next: () => {
          this.notifier.success('Specialty deleted');
          this.specialties.reload();
        },
        error: (err) => this.notifier.error(err),
      });
  }
}
