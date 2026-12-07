import { IsoDate, LocalDateTime } from '../core/models/api.models';

/** Formats a Date as "yyyy-MM-dd" using its local calendar date (no UTC shift). */
export function toIsoDate(date: Date): IsoDate {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Parses "yyyy-MM-dd" into a local Date at midnight. */
export function fromIsoDate(value: IsoDate): Date {
  const [y = 1970, m = 1, d = 1] = value.split('-').map(Number);
  return new Date(y, m - 1, d);
}

/** "2026-12-08T09:30:00" -> "09:30" without any time-zone conversion. */
export function timeOf(value: LocalDateTime): string {
  return value.substring(11, 16);
}

export function today(): Date {
  const now = new Date();
  return new Date(now.getFullYear(), now.getMonth(), now.getDate());
}

export function addDays(date: Date, days: number): Date {
  const copy = new Date(date);
  copy.setDate(copy.getDate() + days);
  return copy;
}

/** API timestamps ending in "Utc" are UTC but serialized without a "Z"; parse them as UTC explicitly. */
export function parseUtc(value: string): number {
  return Date.parse(value.endsWith('Z') ? value : `${value}Z`);
}
