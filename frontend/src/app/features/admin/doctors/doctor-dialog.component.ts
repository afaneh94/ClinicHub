import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Observable } from 'rxjs';
import { ClinicApi } from '../../../core/api/clinic-api.service';
import { errorMessage } from '../../../core/http/problem-details';
import { Doctor } from '../../../core/models/api.models';
import { PASSWORD_PATTERN } from '../../auth/register.component';

/** Create a doctor account (email + initial password) or edit an existing doctor's profile. */
@Component({
  selector: 'app-doctor-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ doctor ? 'Edit doctor' : 'New doctor account' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="content">
        <mat-form-field appearance="outline">
          <mat-label>Full name</mat-label>
          <input matInput formControlName="fullName" maxlength="150" />
          <mat-error>Full name is required</mat-error>
        </mat-form-field>

        @if (!doctor) {
          <mat-form-field appearance="outline">
            <mat-label>Email (login)</mat-label>
            <input matInput formControlName="email" type="email" />
            <mat-error>Enter a valid email</mat-error>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Initial password</mat-label>
            <input matInput formControlName="password" type="password" autocomplete="new-password" />
            <mat-error>8+ characters with upper- and lowercase letters and a digit</mat-error>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>Specialty</mat-label>
          <mat-select formControlName="specialtyId">
            @for (s of specialties() ?? []; track s.id) {
              <mat-option [value]="s.id">{{ s.name }}</mat-option>
            }
          </mat-select>
          <mat-error>Choose a specialty</mat-error>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Bio</mat-label>
          <textarea matInput formControlName="bio" rows="3" maxlength="1000"></textarea>
        </mat-form-field>

        @if (doctor) {
          <mat-slide-toggle formControlName="isActive">Active (bookable, can sign in)</mat-slide-toggle>
        }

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
  styles: `.content { display: flex; flex-direction: column; min-width: min(460px, 80vw); } .error { color: var(--mat-sys-error); }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DoctorDialogComponent {
  protected readonly doctor = inject<Doctor | null>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject(MatDialogRef<DoctorDialogComponent, Doctor>);
  private readonly api = inject(ClinicApi);

  protected readonly specialties = toSignal(this.api.getSpecialties());
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: [this.doctor?.fullName ?? '', [Validators.required, Validators.maxLength(150)]],
    email: ['', this.doctor ? [] : [Validators.required, Validators.email]],
    password: ['', this.doctor ? [] : [Validators.required, Validators.pattern(PASSWORD_PATTERN)]],
    specialtyId: [this.doctor?.specialtyId ?? (null as unknown as number), Validators.required],
    bio: [this.doctor?.bio ?? '', Validators.maxLength(1000)],
    isActive: [this.doctor?.isActive ?? true],
  });

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const bio = v.bio.trim() || null;
    const call: Observable<Doctor> = this.doctor
      ? this.api.updateDoctor(this.doctor.id, { fullName: v.fullName.trim(), specialtyId: v.specialtyId, bio, isActive: v.isActive })
      : this.api.createDoctor({ fullName: v.fullName.trim(), email: v.email.trim(), password: v.password, specialtyId: v.specialtyId, bio });

    this.saving.set(true);
    call.subscribe({
      next: (saved) => this.dialogRef.close(saved),
      error: (err) => {
        this.error.set(errorMessage(err));
        this.saving.set(false);
      },
    });
  }
}
