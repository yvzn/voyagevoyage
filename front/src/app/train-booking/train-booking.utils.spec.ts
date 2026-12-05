import { isoToLocalDateTimeInput, localDateTimeToIso } from './train-booking.utils';

describe('train booking date-time conversion', () => {
  it('adds the local offset when serializing', () => {
    const iso = localDateTimeToIso('2026-04-06T10:00')!;
    expect(iso).toMatch(/^2026-04-06T10:00:00[+-]\d{2}:\d{2}$/);
    expect(new Date(iso).getTime()).toBe(new Date('2026-04-06T10:00').getTime());
  });

  it('returns null for empty values', () => {
    expect(localDateTimeToIso('  ')).toBeNull();
    expect(localDateTimeToIso(null)).toBeNull();
  });

  it('round-trips through local time', () => {
    expect(isoToLocalDateTimeInput(localDateTimeToIso('2026-04-06T10:00'))).toBe('2026-04-06T10:00');
  });

  it('converts zoned values to local time and keeps zoneless ones', () => {
    const d = new Date('2026-06-10T08:30:00Z');
    const pad = (n: number) => String(n).padStart(2, '0');
    expect(isoToLocalDateTimeInput('2026-06-10T08:30:00Z')).toBe(
      `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`,
    );
    expect(isoToLocalDateTimeInput('2026-06-10T08:30:00')).toBe('2026-06-10T08:30');
  });
});
