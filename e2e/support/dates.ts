/** Local-date helpers (yyyy-MM-dd) used to fill `<input type="date">`. */
export function isoDate(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function daysFromToday(days: number): string {
  const d = new Date();
  d.setHours(12, 0, 0, 0);
  d.setDate(d.getDate() + days);
  return isoDate(d);
}

/** Value for `<input type="datetime-local">` (yyyy-MM-ddTHH:mm). */
export function dateTimeLocal(isoDay: string, time: string): string {
  return `${isoDay}T${time}`;
}
