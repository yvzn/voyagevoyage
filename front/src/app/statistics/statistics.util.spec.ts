import { describe, expect, it } from 'vitest';
import { Expense, ExpenseCategory } from '../expense/expense.model';
import { Trip, TripStatus } from '../trip/trip.model';
import { buildAnnualProjection, buildYearStatistics } from './statistics.util';

const trip = (id: string, destination: string): Trip => ({
  id,
  destination,
  startDate: '2025-01-01',
  endDate: '2025-01-02',
  status: TripStatus.Confirmed,
});
const expense = (tripId: string, date: string, category: ExpenseCategory, amount: number): Expense => ({
  id: `${tripId}-${date}-${category}`,
  tripId,
  date,
  category,
  amount,
  description: '',
});

describe('statistics util', () => {
  const trips = [trip('a', 'Paris'), trip('b', 'Paris'), trip('c', 'Lyon')];
  const expenses = [
    expense('a', '2025-01-10', ExpenseCategory.Train, 100),
    expense('b', '2025-02-10', ExpenseCategory.Hotel, 50),
    expense('c', '2025-02-11', ExpenseCategory.Train, 30),
    expense('c', '2024-02-11', ExpenseCategory.Train, 999),
  ];

  it('aggregates by month, category and destination for the given year', () => {
    const stats = buildYearStatistics(expenses, trips, 2025);
    expect(stats.monthlyTotals[0]).toBe(100);
    expect(stats.monthlyTotals[1]).toBe(80);
    expect(stats.total).toBe(180);
    expect(stats.categoryTotals[0]).toEqual({ category: ExpenseCategory.Train, total: 130 });
    expect(stats.destinationAverages).toEqual([
      { destination: 'Paris', average: 75, tripCount: 2 },
      { destination: 'Lyon', average: 30, tripCount: 1 },
    ]);
  });

  it('projects the annual total from the monthly average of elapsed months', () => {
    const monthly = [100, 80, ...Array(10).fill(0)];
    const projection = buildAnnualProjection(monthly, 2025, new Date(2025, 1, 15));
    expect(projection.monthsElapsed).toBe(2);
    expect(projection.projectedTotal).toBe(1080);
    expect(projection.monthlyProjected[1]).toBe(80);
    expect(projection.monthlyProjected[2]).toBe(90);
    expect(projection.monthlyActual[2]).toBeNull();
  });

  it('uses the actual total for past years and nothing for future years', () => {
    const monthly = Array(12).fill(10);
    expect(buildAnnualProjection(monthly, 2024, new Date(2025, 5, 1)).projectedTotal).toBe(120);
    expect(buildAnnualProjection(monthly, 2026, new Date(2025, 5, 1)).projectedTotal).toBe(0);
  });
});
