import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ClinicApi } from '../../../core/api/clinic-api.service';
import { errorMessage } from '../../../core/http/problem-details';
import { Specialty } from '../../../core/models/api.models';

@Component({
  selector: 'app-specialty-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ specialty ? 'Edit specialty' : 'New specialty' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="content">
        <mat-form-field appearance="outline">
          <mat-label>Name</mat-label>
          <input matInput formControlName="name" maxlength="100" />
          <mat-error>Name is required</mat-error>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Description</mat-label>
          <textarea matInput formControlName="description" rows="3" maxlength="500"></textarea>
        </mat-form-field>
        @if (error()) {
          <p class="error" role="alert">{{ error() }}</p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancel</button>
        <button mat-flat-button type="submit" [disabled]="saving()">Save</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `.content { display: flex; flex-direction: column; min-width: min(420px, 80vw); } .error { color: var(--mat-sys-error); }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpecialtyDialogComponent {
  protected readonly specialty = inject<Specialty | null>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<SpecialtyDialogComponent, Specialty>);
  private readonly api = inject(ClinicApi);

  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: [this.specialty?.name ?? '', [Validators.required, Validators.maxLength(100)]],
    description: [this.specialty?.description ?? '', Validators.maxLength(500)],
  });

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    const request = { name: value.name.trim(), description: value.description.trim() || null };
    this.saving.set(true);
    const call = this.specialty ? this.api.updateSpecialty(this.specialty.id, request) : this.api.createSpecialty(request);
    call.subscribe({
      next: (saved) => this.dialogRef.close(saved),
      error: (err) => {
        this.error.set(errorMessage(err));
        this.saving.set(false);
      },
    });
  }
}
