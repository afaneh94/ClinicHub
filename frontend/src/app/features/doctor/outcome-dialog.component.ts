import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Appointment } from '../../core/models/api.models';

export interface OutcomeResult {
  status: 'Completed' | 'NoShow';
  visitNotes: string | null;
}

@Component({
  selector: 'app-outcome-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Record outcome · {{ appointment.patientName }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content>
        <mat-button-toggle-group formControlName="status" aria-label="Outcome">
          <mat-button-toggle value="Completed">Completed</mat-button-toggle>
          <mat-button-toggle value="NoShow">No-show</mat-button-toggle>
        </mat-button-toggle-group>
        <mat-form-field appearance="outline" class="full-width notes">
          <mat-label>Visit notes</mat-label>
          <textarea matInput formControlName="visitNotes" rows="5" maxlength="4000"></textarea>
          <mat-hint align="end">{{ form.controls.visitNotes.value.length }}/4000</mat-hint>
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Close</button>
        <button mat-flat-button type="submit" [disabled]="form.invalid">Save</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `.notes { margin-top: 16px; display: block; } mat-dialog-content { min-width: min(480px, 80vw); }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OutcomeDialogComponent {
  protected readonly appointment = inject<Appointment>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<OutcomeDialogComponent, OutcomeResult>);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    status: [(this.appointment.status === 'NoShow' ? 'NoShow' : 'Completed') as OutcomeResult['status'], Validators.required],
    visitNotes: [this.appointment.visitNotes ?? '', Validators.maxLength(4000)],
  });

  save(): void {
    const { status, visitNotes } = this.form.getRawValue();
    this.dialogRef.close({ status, visitNotes: visitNotes.trim() || null });
  }
}
