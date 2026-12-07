import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { errorMessage } from './problem-details';

@Injectable({ providedIn: 'root' })
export class Notifier {
  private readonly snackBar = inject(MatSnackBar);

  success(message: string): void {
    this.snackBar.open(message, 'OK', { duration: 3000 });
  }

  error(error: unknown, fallback?: string): void {
    this.snackBar.open(errorMessage(error, fallback), 'Dismiss', { duration: 6000, panelClass: 'snack-error' });
  }
}
