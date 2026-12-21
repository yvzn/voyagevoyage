import { TranslateService } from '@ngx-translate/core';
import { Expense, ExpenseCategory } from './expense.model';
import { FiscalRule } from '../fiscal-rule/fiscal-rule.model';
import { PublicHoliday } from '../constraints/constraints.model';
import { PersonalLeave } from '../personal-leave/personal-leave.model';
import { Trip, TripStatus } from '../trip/trip.model';

export const MONTHLY_SUMMARY_CATEGORIES = [
  ExpenseCategory.Meal,
  ExpenseCategory.RemoteWork,
  ExpenseCategory.Train,
  ExpenseCategory.MetroBus,
  ExpenseCategory.Hotel,
] as const;

export const ANNUAL_SUMMARY_CATEGORIES = [
  ExpenseCategory.Meal,
  ExpenseCategory.RemoteWork,
  'travel',
  ExpenseCategory.Hotel,
] as const;

export type MonthlySummaryCategory = (typeof MONTHLY_SUMMARY_CATEGORIES)[number];
export type AnnualSummaryCategory = (typeof ANNUAL_SUMMARY_CATEGORIES)[number];

export interface MonthlySummaryCell {
  category: MonthlySummaryCategory;
  gross: number;
  abatement: number;
  net: number;
  sourceExpenses: Expense[];
}

export type MonthlySummaryDayStatus =
  | { type: 'public-holiday'; id: string; label: string }
  | { type: 'personal-leave'; id: string; label: string; leaveType: PersonalLeave['type'] }
  | { type: 'trip'; id: string; destination: string; tripStatus: TripStatus };

export interface MonthlySummaryDay {
  date: string;
  day: number;
  isDayOff: boolean;
  statuses: MonthlySummaryDayStatus[];
  needsExpenseReview: boolean;
  cells: Partial<Record<MonthlySummaryCategory, MonthlySummaryCell>>;
  dayTotal: number;
}

export interface MonthlyExpenseSummary {
  year: number;
  month: number;
  days: MonthlySummaryDay[];
  categoryTotals: Record<MonthlySummaryCategory, number>;
  grandTotal: number;
}

export interface AnnualSummaryMonth {
  index: number;
  cells: Partial<Record<AnnualSummaryCategory, number>>;
  total: number;
}

export interface AnnualExpenseSummary {
  year: number;
  months: AnnualSummaryMonth[];
  categoryTotals: Record<AnnualSummaryCategory, number>;
  grandTotal: number;
}

export function getApplicableFiscalRule(
  expenseDate: string,
  fiscalRules: FiscalRule[] = [],
): FiscalRule | undefined {
  return fiscalRules
    .filter((rule) => {
      const start = rule.startDate;
      const end = rule.endDate;
      const date = new Date(`${expenseDate}T00:00:00`);
      const startDate = new Date(`${start}T00:00:00`);
      const endDate = new Date(`${end}T00:00:00`);
      return date >= startDate && date <= endDate;
    })
    .sort((a, b) => new Date(`${b.startDate}T00:00:00`).getTime() - new Date(`${a.startDate}T00:00:00`).getTime())[0];
}

function getExpenseNetAmount(expense: Expense, fiscalRule?: FiscalRule): number {
  if (expense.category === ExpenseCategory.Meal && fiscalRule) {
    const subsidy = (fiscalRule.mealVoucherFaceValue * fiscalRule.mealVoucherEmployerContributionPercentage) / 100;
    return Math.max(0, expense.amount - fiscalRule.mealAllowance - subsidy);
  }

  if (expense.category === ExpenseCategory.RemoteWork && fiscalRule) {
    return Math.max(0, expense.amount);
  }

  return expense.amount;
}

function dateToIso(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function getActiveTrips(trips: Trip[] = []): Trip[] {
  return trips.filter((trip) => trip.status !== TripStatus.Cancelled);
}

function excludeCancelledTripExpenses(expenses: Expense[], trips: Trip[] = []): Expense[] {
  const cancelledTripIds = new Set(
    trips.filter((trip) => trip.status === TripStatus.Cancelled).map((trip) => trip.id),
  );
  return expenses.filter((expense) => !cancelledTripIds.has(expense.tripId));
}

function getTripDaySet(trips: Trip[] = []): Set<string> {
  const tripDays = new Set<string>();

  for (const trip of trips) {
    const startDate = new Date(`${trip.startDate}T00:00:00`);
    const endDate = new Date(`${trip.endDate}T00:00:00`);
    const current = new Date(startDate);

    while (current <= endDate) {
      tripDays.add(dateToIso(current));
      current.setDate(current.getDate() + 1);
    }
  }

  return tripDays;
}

function getDateRangeSet(startDate: string, endDate: string): Set<string> {
  const dates = new Set<string>();
  const current = new Date(`${startDate}T00:00:00`);
  const lastDate = new Date(`${endDate}T00:00:00`);

  while (current <= lastDate) {
    dates.add(dateToIso(current));
    current.setDate(current.getDate() + 1);
  }

  return dates;
}

function getRemoteWorkAllowanceCell(
  isoDate: string,
  fiscalRule?: FiscalRule,
  tripDays: Set<string> = new Set(),
  publicHolidayDays: Set<string> = new Set(),
  personalLeaveDays: Set<string> = new Set(),
): MonthlySummaryCell | undefined {
  if (!fiscalRule || fiscalRule.remoteWorkAllowance <= 0) {
    return undefined;
  }

  if (isDayOff(isoDate, publicHolidayDays, personalLeaveDays) || tripDays.has(isoDate)) {
    return undefined;
  }

  return {
    category: ExpenseCategory.RemoteWork,
    gross: fiscalRule.remoteWorkAllowance,
    abatement: 0,
    net: fiscalRule.remoteWorkAllowance,
    sourceExpenses: [],
  };
}

function isDayOff(
  isoDate: string,
  publicHolidayDays: Set<string>,
  personalLeaveDays: Set<string>,
): boolean {
  const dayOfWeek = new Date(`${isoDate}T00:00:00`).getDay();
  return (
    dayOfWeek === 0 ||
    dayOfWeek === 6 ||
    publicHolidayDays.has(isoDate) ||
    personalLeaveDays.has(isoDate)
  );
}

function calculateTotals(
  expenses: Expense[],
  fiscalRule?: FiscalRule,
): { gross: number; abatement: number; net: number; sourceExpenses: Expense[] } {
  const gross = expenses.reduce((sum, expense) => sum + expense.amount, 0);
  if (expenses.length === 0) {
    return { gross: 0, abatement: 0, net: 0, sourceExpenses: [] };
  }

  const net = expenses.reduce((sum, expense) => {
    const value = getExpenseNetAmount(expense, fiscalRule);
    return sum + value;
  }, 0);

  const abatement = gross - net;
  return { gross, abatement, net, sourceExpenses: expenses };
}

export function buildMonthlyExpenseSummary(
  expenses: Expense[],
  year: number,
  monthIndex: number,
  fiscalRules: FiscalRule[] = [],
  trips: Trip[] = [],
  publicHolidays: PublicHoliday[] = [],
  personalLeaves: PersonalLeave[] = [],
  today: Date = new Date(),
): MonthlyExpenseSummary {
  const todayIso = dateToIso(today);
  expenses = excludeCancelledTripExpenses(expenses, trips);
  const totalDaysInMonth = new Date(year, monthIndex + 1, 0).getDate();
  const categoryTotals: Record<MonthlySummaryCategory, number> = {
    [ExpenseCategory.Meal]: 0,
    [ExpenseCategory.RemoteWork]: 0,
    [ExpenseCategory.Train]: 0,
    [ExpenseCategory.MetroBus]: 0,
    [ExpenseCategory.Hotel]: 0,
  };

  const days: MonthlySummaryDay[] = [];
  const activeTrips = getActiveTrips(trips);
  const tripDays = getTripDaySet(activeTrips);
  const publicHolidayDays = new Set(publicHolidays.map((holiday) => holiday.date));
  const publicHolidaysByDay = new Map(publicHolidays.map((holiday) => [holiday.date, holiday]));
  const personalLeaveDays = new Set<string>();
  const personalLeavesByDay = new Map<string, PersonalLeave[]>();
  for (const leave of personalLeaves) {
    for (const date of getDateRangeSet(leave.startDate, leave.endDate)) {
      personalLeaveDays.add(date);
      personalLeavesByDay.set(date, [...(personalLeavesByDay.get(date) ?? []), leave]);
    }
  }
  const tripsByDay = new Map<string, Trip[]>();
  for (const trip of activeTrips) {
    for (const date of getDateRangeSet(trip.startDate, trip.endDate)) {
      tripsByDay.set(date, [...(tripsByDay.get(date) ?? []), trip]);
    }
  }

  for (let day = 1; day <= totalDaysInMonth; day++) {
    const date = new Date(year, monthIndex, day);
    const isoDate = dateToIso(date);
    const dayExpenses = expenses.filter((expense) => expense.date === isoDate);
    const cells: Partial<Record<MonthlySummaryCategory, MonthlySummaryCell>> = {};
    let dayTotal = 0;

    for (const category of MONTHLY_SUMMARY_CATEGORIES) {
      const categoryExpenses = dayExpenses.filter((expense) => expense.category === category);

      if (category === ExpenseCategory.RemoteWork && categoryExpenses.length === 0) {
        const fiscalRule = getApplicableFiscalRule(isoDate, fiscalRules);
        const remoteWorkCell = getRemoteWorkAllowanceCell(
          isoDate,
          fiscalRule,
          tripDays,
          publicHolidayDays,
          personalLeaveDays,
        );
        if (remoteWorkCell) {
          cells[category] = remoteWorkCell;
          categoryTotals[category] += remoteWorkCell.net;
          dayTotal += remoteWorkCell.net;
        }
        continue;
      }

      if (categoryExpenses.length === 0) {
        continue;
      }

      const fiscalRule = getApplicableFiscalRule(isoDate, fiscalRules);
      const { gross, abatement, net, sourceExpenses } = calculateTotals(categoryExpenses, fiscalRule);
      cells[category] = { category, gross, abatement, net, sourceExpenses };
      categoryTotals[category] += net;
      dayTotal += net;
    }

    const dayIsOff = isDayOff(isoDate, publicHolidayDays, personalLeaveDays);
    const statuses: MonthlySummaryDayStatus[] = [];
    if (dayExpenses.length === 0) {
      const holiday = publicHolidaysByDay.get(isoDate);
      if (holiday) {
        statuses.push({ type: 'public-holiday', id: holiday.id, label: holiday.name });
      }
      for (const leave of personalLeavesByDay.get(isoDate) ?? []) {
        statuses.push({
          type: 'personal-leave',
          id: leave.id,
          label: leave.label,
          leaveType: leave.type,
        });
      }
      for (const trip of tripsByDay.get(isoDate) ?? []) {
        statuses.push({
          type: 'trip',
          id: trip.id,
          destination: trip.destination,
          tripStatus: trip.status,
        });
      }
    }

    days.push({
      date: isoDate,
      day,
      isDayOff: dayIsOff,
      statuses,
      needsExpenseReview:
        dayExpenses.length === 0 &&
        statuses.length === 0 &&
        !dayIsOff &&
        dayTotal === 0 &&
        isoDate <= todayIso,
      cells,
      dayTotal,
    });
  }

  const grandTotal = Object.values(categoryTotals).reduce((sum, value) => sum + value, 0);

  return { year, month: monthIndex, days, categoryTotals, grandTotal };
}

export function buildAnnualExpenseSummary(
  expenses: Expense[],
  year: number,
  fiscalRules: FiscalRule[] = [],
  trips: Trip[] = [],
  publicHolidays: PublicHoliday[] = [],
  personalLeaves: PersonalLeave[] = [],
): AnnualExpenseSummary {
  const categoryTotals: Record<AnnualSummaryCategory, number> = {
    [ExpenseCategory.Meal]: 0,
    [ExpenseCategory.RemoteWork]: 0,
    travel: 0,
    [ExpenseCategory.Hotel]: 0,
  };

  const months = Array.from({ length: 12 }, (_, monthIndex) => {
    const monthlySummary = buildMonthlyExpenseSummary(
      expenses,
      year,
      monthIndex,
      fiscalRules,
      trips,
      publicHolidays,
      personalLeaves,
    );
    const cells: Partial<Record<AnnualSummaryCategory, number>> = {};

    for (const category of ANNUAL_SUMMARY_CATEGORIES) {
      if (category === 'travel') {
        const travelAmount =
          monthlySummary.categoryTotals[ExpenseCategory.Train] + monthlySummary.categoryTotals[ExpenseCategory.MetroBus];
        if (travelAmount > 0) {
          cells[category] = travelAmount;
        }
        categoryTotals[category] += travelAmount;
        continue;
      }

      const categoryAmount = monthlySummary.categoryTotals[category];
      if (categoryAmount > 0) {
        cells[category] = categoryAmount;
      }
      categoryTotals[category] += categoryAmount;
    }

    return {
      index: monthIndex,
      cells,
      total: monthlySummary.grandTotal,
    };
  });

  const grandTotal = Object.values(categoryTotals).reduce((sum, value) => sum + value, 0);

  return {
    year,
    months,
    categoryTotals,
    grandTotal,
  };
}

export function formatCurrency(amount: number): string {
  return new Intl.NumberFormat('fr-FR', {
    style: 'currency',
    currency: 'EUR',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);
}

function escapeCsvFormulaValue(value: string): string {
  const trimmed = value.trimStart();
  if (/^[=+\-@]/.test(trimmed)) {
    return `'${value}`;
  }

  return value;
}

function formatCsvCell(value: string | number | null | undefined): string {
  const normalized = value == null ? '' : String(value);
  const sanitized = escapeCsvFormulaValue(normalized).replace(/"/g, '""');
  return `"${sanitized}"`;
}

export function serializeCsvForExcel(rows: Array<Array<string | number | null | undefined>>): string {
  const csvRows = rows.map((row) => row.map(formatCsvCell).join(','));
  return `sep=,\r\n${csvRows.join('\r\n')}\r\n`;
}

export function utf16leEncode(text: string): Uint8Array {
  const bytes = new Uint8Array((text.length + 1) * 2);
  const view = new DataView(bytes.buffer);
  view.setUint16(0, 0xfeff, true);

  for (let index = 0; index < text.length; index += 1) {
    view.setUint16(2 + index * 2, text.charCodeAt(index), true);
  }

  return bytes;
}

function getExportLocale(locale: string): string {
  return locale?.startsWith('fr') ? 'fr-FR' : 'en-US';
}

function getExportLabels(translateService: TranslateService): Record<string, string> {
  return {
    report: translateService.instant('exportCsv.report'),
    monthlyReport: translateService.instant('exportCsv.monthlyReport'),
    annualReport: translateService.instant('exportCsv.annualReport'),
    period: translateService.instant('exportCsv.period'),
    year: translateService.instant('exportCsv.year'),
    month: translateService.instant('exportCsv.month'),
    grandTotal: translateService.instant('exportCsv.grandTotal'),
    date: translateService.instant('exportCsv.date'),
    trip: translateService.instant('exportCsv.trip'),
    category: translateService.instant('exportCsv.category'),
    description: translateService.instant('exportCsv.description'),
    gross: translateService.instant('exportCsv.gross'),
    reduction: translateService.instant('exportCsv.reduction'),
    net: translateService.instant('exportCsv.net'),
    total: translateService.instant('exportCsv.total'),
    fiscalRuleScope: translateService.instant('exportCsv.fiscalRuleScope'),
    startDate: translateService.instant('exportCsv.startDate'),
    endDate: translateService.instant('exportCsv.endDate'),
    mealAllowance: translateService.instant('exportCsv.mealAllowance'),
    mealVoucherFaceValue: translateService.instant('exportCsv.mealVoucherFaceValue'),
    employerContribution: translateService.instant('exportCsv.employerContribution'),
    remoteWorkAllowance: translateService.instant('exportCsv.remoteWorkAllowance'),
    'expenseCategory.train': translateService.instant('expenseCategory.train'),
    'expenseCategory.hotel': translateService.instant('expenseCategory.hotel'),
    'expenseCategory.meal': translateService.instant('expenseCategory.meal'),
    'expenseCategory.metroBus': translateService.instant('expenseCategory.metroBus'),
    'expenseCategory.remoteWork': translateService.instant('expenseCategory.remoteWork'),
    'expenseCategory.other': translateService.instant('expenseCategory.other'),
  };
}

function formatExportNumber(value: number, locale: string): string {
  return new Intl.NumberFormat(getExportLocale(locale), {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value);
}

function formatExportDate(date: string, locale: string): string {
  if (!date) {
    return '';
  }

  return new Intl.DateTimeFormat(getExportLocale(locale), {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date(`${date}T00:00:00`));
}

function toMoney(value: number, locale: string = 'fr-FR'): string {
  return formatExportNumber(value, locale);
}

function getApplicableFiscalRulesForMonth(
  year: number,
  monthIndex: number,
  fiscalRules: FiscalRule[] = [],
): FiscalRule[] {
  const monthStart = new Date(year, monthIndex, 1);
  const monthEnd = new Date(year, monthIndex + 1, 0, 23, 59, 59, 999);

  return fiscalRules
    .filter((rule) => {
      const start = new Date(`${rule.startDate}T00:00:00`);
      const end = new Date(`${rule.endDate}T23:59:59`);
      return end >= monthStart && start <= monthEnd;
    })
    .sort((a, b) => new Date(`${b.startDate}T00:00:00`).getTime() - new Date(`${a.startDate}T00:00:00`).getTime());
}

function getApplicableFiscalRulesForYear(year: number, fiscalRules: FiscalRule[] = []): FiscalRule[] {
  const yearStart = new Date(year, 0, 1);
  const yearEnd = new Date(year, 11, 31, 23, 59, 59, 999);

  return fiscalRules
    .filter((rule) => {
      const start = new Date(`${rule.startDate}T00:00:00`);
      const end = new Date(`${rule.endDate}T23:59:59`);
      return end >= yearStart && start <= yearEnd;
    })
    .sort((a, b) => new Date(`${b.startDate}T00:00:00`).getTime() - new Date(`${a.startDate}T00:00:00`).getTime());
}

function createExpenseExportRows(
  expenses: Expense[],
  fiscalRules: FiscalRule[] = [],
  trips: Trip[] = [],
  year?: number,
  monthIndex?: number,
  locale: string = 'fr-FR',
  labels: Record<string, string> = {},
): Array<Array<string | number>> {
  const tripMap = new Map(trips.map((trip) => [trip.id, trip]));
  const rows: Array<Array<string | number>> = [];

  const relevantExpenses = excludeCancelledTripExpenses(expenses, trips).filter((expense) => {
    const date = new Date(`${expense.date}T00:00:00`);
    const matchesYear = year === undefined || date.getFullYear() === year;
    const matchesMonth = monthIndex === undefined || date.getMonth() === monthIndex;
    return matchesYear && matchesMonth;
  });

  for (const expense of relevantExpenses.sort((a, b) => a.date.localeCompare(b.date))) {
    const fiscalRule = getApplicableFiscalRule(expense.date, fiscalRules);
    const gross = expense.amount;
    const net = getExpenseNetAmount(expense, fiscalRule);
    const abatement = gross - net;
    const trip = tripMap.get(expense.tripId);

    rows.push([
      expense.date,
      trip?.destination ?? '',
      labels[`expenseCategory.${expense.category}`],
      expense.description,
      toMoney(gross, locale),
      toMoney(abatement, locale),
      toMoney(net, locale),
    ]);
  }

  return rows;
}

function createRemoteWorkAllowanceRows(
  summary: MonthlyExpenseSummary,
  locale: string = 'fr-FR',
  translateService?: TranslateService,
): Array<Array<string | number>> {
  const rows: Array<Array<string | number>> = [];
  const labels = getExportLabels(translateService ?? ({ instant: (key: string) => key } as TranslateService));

  for (const day of summary.days) {
    const remoteWorkCell = day.cells[ExpenseCategory.RemoteWork];
    if (!remoteWorkCell || remoteWorkCell.sourceExpenses.length > 0) {
      continue;
    }

    rows.push([
      day.date,
      '',
      labels[`expenseCategory.${ExpenseCategory.RemoteWork}`],
      labels['remoteWorkAllowance'],
      toMoney(remoteWorkCell.gross, locale),
      toMoney(remoteWorkCell.abatement, locale),
      toMoney(remoteWorkCell.net, locale),
    ]);
  }

  return rows;
}

export function buildMonthlyExpenseExportCsv(
  expenses: Expense[],
  fiscalRules: FiscalRule[] = [],
  trips: Trip[] = [],
  year: number,
  monthIndex: number,
  locale: string = 'fr-FR',
  translateService?: TranslateService,
  publicHolidays: PublicHoliday[] = [],
  personalLeaves: PersonalLeave[] = [],
): string {
  const labels = getExportLabels(translateService ?? ({ instant: (key: string) => key } as TranslateService));
  const summary = buildMonthlyExpenseSummary(
    expenses,
    year,
    monthIndex,
    fiscalRules,
    trips,
    publicHolidays,
    personalLeaves,
  );
  const fiscalRuleRows = getApplicableFiscalRulesForMonth(year, monthIndex, fiscalRules);
  const detailRows = createExpenseExportRows(expenses, fiscalRules, trips, year, monthIndex, locale, labels);
  const remoteWorkRows = createRemoteWorkAllowanceRows(summary, locale, translateService);
  const mergedDetailRows = [...detailRows, ...remoteWorkRows].sort((left, right) => {
    const leftDate = new Date(`${left[0]}T00:00:00`).getTime();
    const rightDate = new Date(`${right[0]}T00:00:00`).getTime();
    return leftDate - rightDate;
  });

  const localizedDetailRows = mergedDetailRows.map((row) => [
    formatExportDate(String(row[0]), locale),
    ...(row.slice(1) as Array<string | number | null | undefined>),
  ]);

  const rows: Array<Array<string | number | null | undefined>> = [
    [labels['report'], labels['monthlyReport']],
    [labels['period'], `${year}-${String(monthIndex + 1).padStart(2, '0')}`],
    [labels['grandTotal'], toMoney(summary.grandTotal, locale)],
    [],
    [labels['date'], labels['trip'], labels['category'], labels['description'], labels['gross'], labels['reduction'], labels['net']],
    ...localizedDetailRows,
    [],
    [labels['category'], labels['total']],
    ...MONTHLY_SUMMARY_CATEGORIES.map((category) => [category, toMoney(summary.categoryTotals[category], locale)]),
    [],
    [labels['fiscalRuleScope'], labels['startDate'], labels['endDate'], labels['mealAllowance'], labels['mealVoucherFaceValue'], labels['employerContribution'], labels['remoteWorkAllowance']],
    ...fiscalRuleRows.map((rule) => [
      rule.id,
      formatExportDate(rule.startDate, locale),
      formatExportDate(rule.endDate, locale),
      toMoney(rule.mealAllowance, locale),
      toMoney(rule.mealVoucherFaceValue, locale),
      toMoney(rule.mealVoucherEmployerContributionPercentage, locale),
      toMoney(rule.remoteWorkAllowance, locale),
    ]),
  ];

  return serializeCsvForExcel(rows);
}

export function buildAnnualExpenseExportCsv(
  expenses: Expense[],
  fiscalRules: FiscalRule[] = [],
  trips: Trip[] = [],
  year: number,
  locale: string = 'fr-FR',
  translateService?: TranslateService,
  publicHolidays: PublicHoliday[] = [],
  personalLeaves: PersonalLeave[] = [],
): string {
  const labels = getExportLabels(translateService ?? ({ instant: (key: string) => key } as TranslateService));
  const summary = buildAnnualExpenseSummary(expenses, year, fiscalRules, trips, publicHolidays, personalLeaves);
  const fiscalRuleRows = getApplicableFiscalRulesForYear(year, fiscalRules);

  const rows: Array<Array<string | number | null | undefined>> = [
    [labels['report'], labels['annualReport']],
    [labels['year'], year],
    [labels['grandTotal'], toMoney(summary.grandTotal, locale)],
    [],
    [labels['month'], labels['total']],
    ...summary.months.map((month) => [
      new Intl.DateTimeFormat(getExportLocale(locale), { month: 'long' }).format(new Date(year, month.index, 1)),
      toMoney(month.total, locale),
    ]),
    [],
    [labels['category'], labels['total']],
    ...ANNUAL_SUMMARY_CATEGORIES.map((category) => [
      category === 'travel' ? 'travel' : category,
      toMoney(summary.categoryTotals[category], locale),
    ]),
    [],
    [labels['fiscalRuleScope'], labels['startDate'], labels['endDate'], labels['mealAllowance'], labels['mealVoucherFaceValue'], labels['employerContribution'], labels['remoteWorkAllowance']],
    ...fiscalRuleRows.map((rule) => [
      rule.id,
      formatExportDate(rule.startDate, locale),
      formatExportDate(rule.endDate, locale),
      toMoney(rule.mealAllowance, locale),
      toMoney(rule.mealVoucherFaceValue, locale),
      toMoney(rule.mealVoucherEmployerContributionPercentage, locale),
      toMoney(rule.remoteWorkAllowance, locale),
    ]),
  ];

  return serializeCsvForExcel(rows);
}
