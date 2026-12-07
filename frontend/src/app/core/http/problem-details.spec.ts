import { HttpErrorResponse } from '@angular/common/http';
import { errorMessage } from './problem-details';

describe('errorMessage', () => {
  it('prefers the first validation error', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'One or more validation errors occurred.', errors: { StartTime: ['Pick a time on a 30-minute boundary.'] } },
    });
    expect(errorMessage(error)).toBe('Pick a time on a 30-minute boundary.');
  });

  it('falls back to detail, then title', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 409, error: { title: 'Conflict', detail: 'That slot was just taken.' } }))).toBe(
      'That slot was just taken.',
    );
    expect(errorMessage(new HttpErrorResponse({ status: 404, error: { title: 'Not Found' } }))).toBe('Not Found');
  });

  it('explains network failures and non-HTTP errors', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 0 }))).toContain('Cannot reach the server');
    expect(errorMessage(new Error('boom'), 'Fallback')).toBe('Fallback');
  });
});
