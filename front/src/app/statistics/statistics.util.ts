import { Expense, ExpenseCategory } from '../expense/expense.model';
import { Trip } from '../trip/trip.model';

export interface YearStatistics {
  monthlyTotals: number[];
  categoryTotals: { category: ExpenseCategory; total: number }[];
  destinationAverages: { destination: string; average: number; tripCount: number }[];
  total: number;
}

export interface AnnualProjection {
  monthlyActual: (number | null)[];
  monthlyProjected: (number | null)[];
  projectedTotal: number;
  monthsElapsed: number;
}

const round2 = (value: number): number => Math.round(value * 100) / 100;

const expensesOfYear = (expenses: Expense[], year: number): Expense[] =>
  expenses.filter((expense) => Number(expense.date.slice(0, 4)) === year);

export function buildYearStatistics(
  expenses: Expense[],
  trips: Trip[],
  year: number,
): YearStatistics {
  const yearExpenses = expensesOfYear(expenses, year);
  const monthlyTotals = Array.from({ length: 12 }, () => 0);
  const byCategory = new Map<ExpenseCategory, number>();
  const byTrip = new Map<string, number>();

  for (const expense of yearExpenses) {
    const month = Number(expense.date.slice(5, 7)) - 1;
    if (month >= 0 && month < 12) {
      monthlyTotals[month] += expense.amount;
    }
    byCategory.set(expense.category, (byCategory.get(expense.category) ?? 0) + expense.amount);
    byTrip.set(expense.tripId, (byTrip.get(expense.tripId) ?? 0) + expense.amount);
  }

  const byDestination = new Map<string, { total: number; tripCount: number }>();
  for (const trip of trips) {
    const tripTotal = byTrip.get(trip.id);
    if (tripTotal === undefined) {
      continue;
    }
    const entry = byDestination.get(trip.destination) ?? { total: 0, tripCount: 0 };
    entry.total += tripTotal;
    entry.tripCount += 1;
    byDestination.set(trip.destination, entry);
  }

  return {
    monthlyTotals: monthlyTotals.map(round2),
    categoryTotals: [...byCategory.entries()]
      .map(([category, total]) => ({ category, total: round2(total) }))
      .sort((a, b) => b.total - a.total),
    destinationAverages: [...byDestination.entries()]
      .map(([destination, { total, tripCount }]) => ({
        destination,
        average: round2(total / tripCount),
        tripCount,
      }))
      .sort((a, b) => b.average - a.average),
    total: round2(monthlyTotals.reduce((sum, value) => sum + value, 0)),
  };
}

/**
 * Projects the annual total from the monthly average of the completed months of the year.
 * The current (partial) month is not averaged as a full month: it is projected at
 * max(actual so far, average). If no month is completed yet (January), the partial
 * current month is the only available basis.
 * For past years every month is elapsed (projection equals actual); for future years nothing is projected.
 */
export function buildAnnualProjection(
  monthlyTotals: number[],
  year: number,
  today: Date = new Date(),
): AnnualProjection {
  const currentYear = today.getFullYear();
  const monthsElapsed = year < currentYear ? 12 : year > currentYear ? 0 : today.getMonth() + 1;
  const monthsCompleted = year === currentYear ? monthsElapsed - 1 : monthsElapsed;
  const sum = (values: number[]) => values.reduce((total, value) => total + value, 0);

  const average =
    monthsCompleted > 0
      ? sum(monthlyTotals.slice(0, monthsCompleted)) / monthsCompleted
      : monthsElapsed > 0
        ? monthlyTotals[0]
        : 0;
  const currentMonthIndex = monthsElapsed - 1;
  const currentMonthProjected = Math.max(monthlyTotals[currentMonthIndex] ?? 0, average);
  const isProjecting = year === currentYear;

  return {
    monthlyActual: monthlyTotals.map((value, index) => (index < monthsElapsed ? value : null)),
    monthlyProjected: monthlyTotals.map((_, index) => {
      if (!isProjecting || index < currentMonthIndex) {
        return null;
      }
      return round2(index === currentMonthIndex ? currentMonthProjected : average);
    }),
    projectedTotal: round2(
      isProjecting
        ? sum(monthlyTotals.slice(0, monthsCompleted)) +
            currentMonthProjected +
            average * (12 - monthsElapsed)
        : sum(monthlyTotals.slice(0, monthsElapsed)),
    ),
    monthsElapsed,
  };
}
