import { addDays, fromIsoDate, parseUtc, timeOf, toIsoDate } from './date-utils';

describe('date-utils', () => {
  it('formats and parses local calendar dates without a UTC shift', () => {
    const date = new Date(2026, 0, 5, 23, 30); // late evening: toISOString() would roll over in UTC+ zones
    expect(toIsoDate(date)).toBe('2026-01-05');
    expect(fromIsoDate('2026-01-05')).toEqual(new Date(2026, 0, 5));
  });

  it('extracts the clock time from a clinic-local timestamp', () => {
    expect(timeOf('2026-12-08T09:30:00')).toBe('09:30');
  });

  it('adds days across month boundaries without mutating the input', () => {
    const start = new Date(2026, 0, 30);
    expect(toIsoDate(addDays(start, 3))).toBe('2026-02-02');
    expect(toIsoDate(start)).toBe('2026-01-30');
  });

  it('treats API UTC timestamps without a zone designator as UTC', () => {
    expect(parseUtc('2026-12-08T09:30:00')).toBe(Date.UTC(2026, 11, 8, 9, 30));
    expect(parseUtc('2026-12-08T09:30:00Z')).toBe(Date.UTC(2026, 11, 8, 9, 30));
  });
});
