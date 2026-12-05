import { Trip, TripStatus } from '../trip/trip.model';
import { MILLISECONDS_PER_DAY, parseISODateUTC } from '../planning-dashboard/planning-dashboard.utils';

/** Returns the list of confirmed trips without train booking that start within the threshold window. */
export function getTripsNeedingTrainBooking(
  trips: Trip[],
  thresholdDays: number,
): Trip[] {
  const now = new Date();
  const todayTs = Date.UTC(now.getFullYear(), now.getMonth(), now.getDate());
  const thresholdTs = todayTs + thresholdDays * MILLISECONDS_PER_DAY;

  return trips
    .filter((trip) => {
      if (trip.status !== TripStatus.Confirmed) return false;
      if (trip.trainBooking) return false;
      const startTs = parseISODateUTC(trip.startDate);
      return startTs > todayTs && startTs <= thresholdTs;
    })
    .sort((a, b) => a.startDate.localeCompare(b.startDate));
}

/** Converts a `datetime-local` value (browser local time) to an ISO 8601 string with an explicit UTC offset. */
export function localDateTimeToIso(value: string | null | undefined): string | null {
  const trimmed = value?.trim();
  if (!trimmed) return null;
  const date = new Date(trimmed);
  if (Number.isNaN(date.getTime())) return null;
  const pad = (n: number, len = 2) => String(Math.abs(n)).padStart(len, '0');
  const offset = -date.getTimezoneOffset();
  const sign = offset >= 0 ? '+' : '-';
  return (
    `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
    `T${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}` +
    `${sign}${pad(Math.floor(Math.abs(offset) / 60))}:${pad(Math.abs(offset) % 60)}`
  );
}

/** Converts an ISO 8601 string to a `datetime-local` value expressed in the browser's local time. */
export function isoToLocalDateTimeInput(value: string | null | undefined): string {
  if (!value) return '';
  const hasZone = /(Z|[+-]\d{2}:?\d{2})$/i.test(value);
  if (!hasZone) return value.slice(0, 16);
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}
