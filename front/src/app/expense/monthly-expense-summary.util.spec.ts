import { TranslateService } from '@ngx-translate/core';
import { describe, expect, it } from 'vitest';
import { Expense, ExpenseCategory } from './expense.model';
import { FiscalRule } from '../fiscal-rule/fiscal-rule.model';
import { LeaveType } from '../personal-leave/personal-leave.model';
import { NoTravelDay } from '../no-travel-days/no-travel-day.model';
import { isNoTravelDate } from '../no-travel-days/no-travel-day.utils';
import { Trip, TripStatus } from '../trip/trip.model';
import {
  ANNUAL_SUMMARY_CATEGORIES,
  buildAnnualExpenseExportCsv,
  buildAnnualExpenseSummary,
  buildMonthlyExpenseExportCsv,
  buildMonthlyExpenseSummary,
  serializeCsvForExcel,
  utf16leEncode,
} from './monthly-expense-summary.util';

const fakeTranslateService = {
  instant: (key: string) => ({
    'exportCsv.report': 'Report',
    'exportCsv.monthlyReport': 'Monthly expense summary',
    'exportCsv.annualReport': 'Annual expense summary',
    'exportCsv.period': 'Period',
    'exportCsv.year': 'Year',
    'exportCsv.month': 'Month',
    'exportCsv.grandTotal': 'Grand total',
    'exportCsv.date': 'Date',
    'exportCsv.trip': 'Trip',
    'exportCsv.category': 'Category',
    'exportCsv.description': 'Description',
    'exportCsv.gross': 'Gross',
    'exportCsv.reduction': 'Reduction',
    'exportCsv.net': 'Net',
    'exportCsv.total': 'Total',
    'exportCsv.fiscalRuleScope': 'Fiscal rule scope',
    'exportCsv.startDate': 'Start date',
    'exportCsv.endDate': 'End date',
    'exportCsv.mealAllowance': 'Meal allowance',
    'exportCsv.mealVoucherFaceValue': 'Meal voucher face value',
    'exportCsv.employerContribution': 'Employer contribution %',
    'exportCsv.remoteWorkAllowance': 'Remote work allowance',
    'expenseCategory.train': 'Train',
    'expenseCategory.hotel': 'Hotel',
    'expenseCategory.meal': 'Meal',
    'expenseCategory.metroBus': 'Metro / Bus',
    'expenseCategory.remoteWork': 'Remote work',
    'expenseCategory.other': 'Other',
  })[key] ?? key,
} as Pick<TranslateService, 'instant'>;

function makeExpense(
  date: string,
  category: ExpenseCategory,
  amount: number,
  tripId = 'trip-1',
  description = 'Expense',
): Expense {
  return {
    id: `${date}-${category}-${amount}`,
    tripId,
    date,
    category,
    amount,
    description,
  };
}

describe('buildMonthlyExpenseSummary', () => {
  const rule: FiscalRule = {
    id: 'rule-1',
    startDate: '2026-02-01',
    endDate: '2026-02-28',
    mealAllowance: 20,
    mealVoucherFaceValue: 10,
    mealVoucherEmployerContributionPercentage: 60,
    remoteWorkAllowance: 12,
  };

  it('aggregates same-day same-category expenses and keeps every day of the month in the grid', () => {
    const expenses = [
      makeExpense('2026-02-03', ExpenseCategory.Meal, 30),
      makeExpense('2026-02-03', ExpenseCategory.Meal, 50),
      makeExpense('2026-02-03', ExpenseCategory.Train, 42),
      makeExpense('2026-02-10', ExpenseCategory.Hotel, 120),
    ];

    const summary = buildMonthlyExpenseSummary(expenses, 2026, 1, [rule]);

    expect(summary.days.length).toBe(28);
    expect(summary.days[2].cells[ExpenseCategory.Meal]).toBeDefined();
    expect(summary.days[2].cells[ExpenseCategory.Meal]?.gross).toBe(80);
    expect(summary.days[2].cells[ExpenseCategory.Meal]?.net).toBe(28);
    expect(summary.days[2].cells[ExpenseCategory.Train]?.gross).toBe(42);
    expect(summary.days[9].cells[ExpenseCategory.Hotel]?.gross).toBe(120);
    expect(summary.categoryTotals[ExpenseCategory.Meal]).toBe(28);
    expect(summary.categoryTotals[ExpenseCategory.Train]).toBe(42);
    expect(summary.categoryTotals[ExpenseCategory.Hotel]).toBe(120);
  });

  it('uses the fiscal rule for meal expenses and leaves empty cells blank when no amount exists', () => {
    const expenses = [
      makeExpense('2026-02-05', ExpenseCategory.Meal, 100),
      makeExpense('2026-02-07', ExpenseCategory.MetroBus, 12),
    ];

    const summary = buildMonthlyExpenseSummary(expenses, 2026, 1, [rule]);

    expect(summary.days[4].cells[ExpenseCategory.Meal]?.gross).toBe(100);
    expect(summary.days[4].cells[ExpenseCategory.Meal]?.abatement).toBe(26);
    expect(summary.days[4].cells[ExpenseCategory.Meal]?.net).toBe(74);
    expect(summary.days[6].cells[ExpenseCategory.MetroBus]?.gross).toBe(12);
    expect(summary.days[4].cells[ExpenseCategory.Train]).toBeUndefined();
    expect(summary.days[6].cells[ExpenseCategory.Meal]).toBeUndefined();
  });

  it('adds the remote work allowance for eligible workdays outside trips', () => {
    const trip: Trip = {
      id: 'trip-remote-work',
      startDate: '2026-02-03',
      endDate: '2026-02-03',
      destination: 'Paris',
      status: TripStatus.Planned,
    };

    const summary = buildMonthlyExpenseSummary([], 2026, 1, [rule], [trip]);

    expect(summary.days[1].cells[ExpenseCategory.RemoteWork]?.net).toBe(12);
    expect(summary.days[2].cells[ExpenseCategory.RemoteWork]).toBeUndefined();
    expect(summary.categoryTotals[ExpenseCategory.RemoteWork]).toBe(228);
  });

  it('does not add remote work allowance on public holidays or personal leaves', () => {
    const holiday = { id: 'holiday-1', date: '2026-02-02', name: 'Holiday', region: 'france-metropole' };
    const leave = { id: 'leave-1', startDate: '2026-02-06', endDate: '2026-02-06', type: LeaveType.Annual, label: 'Leave' };

    const summary = buildMonthlyExpenseSummary([], 2026, 1, [rule], [], [holiday], [leave]);

    expect(summary.days[1].cells[ExpenseCategory.RemoteWork]).toBeUndefined();
    expect(summary.days[5].cells[ExpenseCategory.RemoteWork]).toBeUndefined();
    expect(summary.days[2].cells[ExpenseCategory.RemoteWork]?.net).toBe(12);
  });

  it('marks weekends, public holidays, and inclusive personal leave dates as days off', () => {
    const holiday = { id: 'holiday-1', date: '2026-02-02', name: 'Holiday', region: 'france-metropole' };
    const leave = { id: 'leave-1', startDate: '2026-02-09', endDate: '2026-02-10', type: LeaveType.Annual, label: 'Leave' };

    const summary = buildMonthlyExpenseSummary([], 2026, 1, [], [], [holiday], [leave]);
    const dayOffByDate = new Map(summary.days.map(({ date, isDayOff }) => [date, isDayOff]));

    expect(dayOffByDate.get('2026-02-01')).toBe(true);
    expect(dayOffByDate.get('2026-02-07')).toBe(true);
    expect(dayOffByDate.get('2026-02-02')).toBe(true);
    expect(dayOffByDate.get('2026-02-09')).toBe(true);
    expect(dayOffByDate.get('2026-02-10')).toBe(true);
    expect(dayOffByDate.get('2026-02-03')).toBe(false);
  });

  it('adds contextual statuses only to days without expenses and flags unexplained working days', () => {
    const holiday = { id: 'holiday-1', date: '2026-02-02', name: 'Public holiday', region: 'france-metropole' };
    const leave = { id: 'leave-1', startDate: '2026-02-03', endDate: '2026-02-03', type: LeaveType.Annual, label: 'Vacation' };
    const trip: Trip = {
      id: 'trip-planned',
      startDate: '2026-02-04',
      endDate: '2026-02-04',
      destination: 'Paris',
      status: TripStatus.Planned,
    };
    const cancelledTrip: Trip = {
      id: 'trip-cancelled',
      startDate: '2026-02-06',
      endDate: '2026-02-06',
      destination: 'Lyon',
      status: TripStatus.Cancelled,
    };

    const summary = buildMonthlyExpenseSummary(
      [makeExpense('2026-02-04', ExpenseCategory.Meal, 20, trip.id)],
      2026,
      1,
      [],
      [trip, cancelledTrip],
      [holiday],
      [leave],
    );
    const byDate = new Map(summary.days.map((day) => [day.date, day]));

    expect(byDate.get('2026-02-02')?.statuses).toEqual([
      { type: 'public-holiday', id: 'holiday-1', label: 'Public holiday' },
    ]);
    expect(byDate.get('2026-02-03')?.statuses).toEqual([
      { type: 'personal-leave', id: 'leave-1', label: 'Vacation', leaveType: LeaveType.Annual },
    ]);
    expect(byDate.get('2026-02-04')?.statuses).toEqual([]);
    expect(byDate.get('2026-02-05')?.needsExpenseReview).toBe(true);
    expect(byDate.get('2026-02-06')?.needsExpenseReview).toBe(true);
    expect(byDate.get('2026-02-01')?.needsExpenseReview).toBe(false);
  });

  it('does not flag future days for review', () => {
    const today = new Date(2026, 1, 10);

    const summary = buildMonthlyExpenseSummary([], 2026, 1, [], [], [], [], today);
    const byDate = new Map(summary.days.map((day) => [day.date, day]));

    expect(byDate.get('2026-02-09')?.needsExpenseReview).toBe(true);
    expect(byDate.get('2026-02-10')?.needsExpenseReview).toBe(true);
    expect(byDate.get('2026-02-11')?.needsExpenseReview).toBe(false);
    expect(byDate.get('2026-02-27')?.needsExpenseReview).toBe(false);
  });

  it('does not flag working days that only have a computed remote-work allowance', () => {
    const summary = buildMonthlyExpenseSummary([], 2026, 1, [rule], [], [], [], new Date(2026, 2, 1));
    const monday = summary.days[1];

    expect(monday.cells[ExpenseCategory.RemoteWork]?.net).toBe(12);
    expect(monday.dayTotal).toBeGreaterThan(0);
    expect(monday.needsExpenseReview).toBe(false);
  });

  it('keeps remote-work allowance on no-travel days', () => {
    const noTravelDay: NoTravelDay = {
      id: 'no-travel-1',
      startDate: '2026-02-02',
      endDate: '2026-02-02',
      isRecurring: true,
      label: 'Important meeting',
    };
    expect(isNoTravelDate('2026-02-02', [noTravelDay])).toBe(true);

    const summary = buildMonthlyExpenseSummary([], 2026, 1, [rule]);
    expect(summary.days[1].cells[ExpenseCategory.RemoteWork]?.net).toBe(12);
  });

  it('sums the grand total across all categories', () => {
    const expenses = [
      makeExpense('2026-02-01', ExpenseCategory.Meal, 50),
      makeExpense('2026-02-01', ExpenseCategory.Train, 20),
      makeExpense('2026-02-02', ExpenseCategory.Hotel, 90),
    ];

    const summary = buildMonthlyExpenseSummary(expenses, 2026, 1, [rule]);

    expect(summary.grandTotal).toBe(50 - 20 - 6 + 20 + 90 + 12 * 20);
  });

  it('builds an annual summary with 12 months and aggregated travel totals', () => {
    const annualRule: FiscalRule = {
      ...rule,
      startDate: '2026-01-01',
      endDate: '2026-12-31',
    };

    const expenses = [
      makeExpense('2026-01-04', ExpenseCategory.Meal, 60),
      makeExpense('2026-01-07', ExpenseCategory.Train, 30),
      makeExpense('2026-01-11', ExpenseCategory.MetroBus, 15),
      makeExpense('2026-02-05', ExpenseCategory.Meal, 100),
      makeExpense('2026-02-12', ExpenseCategory.Hotel, 180),
      makeExpense('2026-06-15', ExpenseCategory.RemoteWork, 50),
    ];

    const summary = buildAnnualExpenseSummary(expenses, 2026, [annualRule]);
    const juneMonthlySummary = buildMonthlyExpenseSummary(expenses, 2026, 5, [annualRule]);

    expect(summary.months).toHaveLength(12);
    expect(summary.months[0].cells[ExpenseCategory.Meal]).toBe(60 - 20 - 6);
    expect(summary.months[0].cells.travel).toBe(45);
    expect(summary.months[0].cells[ExpenseCategory.Hotel]).toBeUndefined();
    expect(summary.months[1].cells[ExpenseCategory.Meal]).toBe(100 - 20 - 6);
    expect(summary.months[1].cells[ExpenseCategory.Hotel]).toBe(180);
    expect(summary.months[5].cells[ExpenseCategory.RemoteWork]).toBe(
      juneMonthlySummary.categoryTotals[ExpenseCategory.RemoteWork],
    );
    expect(summary.categoryTotals[ExpenseCategory.Meal]).toBe((60 - 20 - 6) + (100 - 20 - 6));
    expect(summary.categoryTotals.travel).toBe(45);
    expect(summary.categoryTotals[ExpenseCategory.Hotel]).toBe(180);
    expect(ANNUAL_SUMMARY_CATEGORIES).toEqual([
      ExpenseCategory.Meal,
      ExpenseCategory.RemoteWork,
      'travel',
      ExpenseCategory.Hotel,
    ]);
  });

  it('exports monthly summaries in an Excel-compatible CSV format', () => {
    const expenses = [
      makeExpense('2026-02-03', ExpenseCategory.Meal, 100, 'trip-1', '=SUM(A1:A2)'),
      makeExpense('2026-02-05', ExpenseCategory.Train, 90),
    ];

    const csv = buildMonthlyExpenseExportCsv(expenses, [rule], [], 2026, 1, 'en-US', fakeTranslateService as TranslateService);

    expect(csv.startsWith('sep=,\r\n')).toBe(true);
    expect(csv).toContain('"Date","Trip","Category","Description","Gross","Reduction","Net"');
    expect(csv).toContain("'=SUM(A1:A2)");
    expect(csv).toContain('"02/05/2026","","Train","Expense","90.00","0.00","90.00"');
    expect(csv.indexOf('"03/02/2026"')).toBeLessThan(csv.indexOf('"02/05/2026"'));
  });

  it('translates automatically generated remote-work allowance categories', () => {
    const csv = buildMonthlyExpenseExportCsv([], [rule], [], 2026, 1, 'en-US', fakeTranslateService as TranslateService);

    expect(csv).toContain('"02/02/2026","","Remote work","Remote work allowance"');
  });

  it('exports annual summaries and keeps CSV BOM/encoding requirements', () => {
    const expenses = [
      makeExpense('2026-01-04', ExpenseCategory.Meal, 60),
      makeExpense('2026-06-15', ExpenseCategory.RemoteWork, 50),
    ];

    const csv = buildAnnualExpenseExportCsv(expenses, [rule], [], 2026, 'en-US', fakeTranslateService as TranslateService);
    const encoded = utf16leEncode(csv);

    expect(csv).toContain('"Report","Annual expense summary"');
    expect(csv).toContain('"Fiscal rule scope","Start date","End date","Meal allowance"');
    expect(csv).not.toContain('"01/04/2026"');
    expect(Array.from(encoded.slice(0, 2))).toEqual([0xff, 0xfe]);
  });

  it('sanitizes formula-like values before CSV serialization', () => {
    const csv = serializeCsvForExcel([['Description'], ['=CMD|whoami']]);

    expect(csv).toContain("'=CMD|whoami");
    expect(csv).toContain('\r\n');
  });
});

describe('cancelled trips', () => {
  const rule: FiscalRule = {
    id: 'rule-1',
    startDate: '2026-02-01',
    endDate: '2026-02-28',
    mealAllowance: 20,
    mealVoucherFaceValue: 10,
    mealVoucherEmployerContributionPercentage: 60,
    remoteWorkAllowance: 12,
  };
  const activeTrip: Trip = { id: 'trip-1', startDate: '2026-02-05', endDate: '2026-02-05', destination: 'Lyon', status: TripStatus.Planned };
  const cancelledTrip: Trip = { id: 'trip-2', startDate: '2026-02-03', endDate: '2026-02-03', destination: 'Nantes', status: TripStatus.Cancelled };
  const expenses = [
    makeExpense('2026-02-05', ExpenseCategory.Train, 40, 'trip-1'),
    makeExpense('2026-02-03', ExpenseCategory.Train, 100, 'trip-2', 'Cancelled train'),
  ];

  it('excludes cancelled-trip expenses from monthly totals', () => {
    const summary = buildMonthlyExpenseSummary(expenses, 2026, 1, [rule], [activeTrip, cancelledTrip]);

    expect(summary.categoryTotals[ExpenseCategory.Train]).toBe(40);
    expect(summary.days[2].cells[ExpenseCategory.Train]).toBeUndefined();
  });

  it('excludes cancelled-trip expenses from annual totals', () => {
    const summary = buildAnnualExpenseSummary(expenses, 2026, [rule], [activeTrip, cancelledTrip]);

    expect(summary.categoryTotals['travel']).toBe(40);
  });

  it('grants remote work allowance on days covered only by a cancelled trip', () => {
    const summary = buildMonthlyExpenseSummary(expenses, 2026, 1, [rule], [activeTrip, cancelledTrip]);

    expect(summary.days[2].cells[ExpenseCategory.RemoteWork]?.net).toBe(12);
    expect(summary.days[4].cells[ExpenseCategory.RemoteWork]).toBeUndefined();
  });

  it('excludes cancelled-trip expenses from CSV exports', () => {
    const monthly = buildMonthlyExpenseExportCsv(expenses, [rule], [activeTrip, cancelledTrip], 2026, 1, 'en', fakeTranslateService as TranslateService);
    const annual = buildAnnualExpenseExportCsv(expenses, [rule], [activeTrip, cancelledTrip], 2026, 'en', fakeTranslateService as TranslateService);

    expect(monthly).not.toContain('Cancelled train');
    expect(annual).not.toContain('Cancelled train');
    expect(monthly).toContain('Lyon');
  });
});
