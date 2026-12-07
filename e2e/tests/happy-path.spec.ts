import { expect, test, type Locator, type Page } from '@playwright/test';
import { BATCH_URL } from '../playwright.config';
import { dateTimeLocal, daysFromToday } from '../support/dates';
import { t } from '../support/i18n';

/**
 * Full "happy path" through the application, as one serial scenario.
 * Every piece of created data carries a per-run suffix so re-runs against a
 * persistent dev database never collide with leftovers.
 */
const run = Date.now().toString(36).toUpperCase();
const tripA = `E2E-A-${run}`; // from planning suggestions -> confirmed -> bookings, expenses
const tripB = `E2E-B-${run}`; // edited into the past -> triggers alerts
const tripC = `E2E-C-${run}`; // filler
const trainVoucher = `TRAIN-${run}`;
const hotelVoucher = `HOTEL-${run}`;

const state = { tripAId: '', tripBId: '', tripAStart: '', tripAEnd: '' };

test.describe.configure({ mode: 'serial' });

// ---------------------------------------------------------------- helpers

function dialog(page: Page, titleKey: string): Locator {
  return page.getByRole('dialog', { name: t(titleKey) });
}

async function expectSaved(form: Locator) {
  await expect(form).toBeHidden();
}

async function createTripFromCalendar(page: Page, destination: string, start: string, end: string) {
  await page.goto('/calendar');
  await page.getByRole('button', { name: t('newTripButton') }).first().click();
  const form = dialog(page, 'tripForm.createTitle');
  await form.getByLabel(t('tripForm.destination')).fill(destination);
  await form.locator('#trip-start-date').fill(start);
  await form.locator('#trip-end-date').fill(end);
  await form.getByRole('button', { name: t('tripForm.save') }).click();
  await expectSaved(form);
}

async function tripIdByDestination(page: Page, destination: string): Promise<string> {
  // Front proxies /api to the server (mock auth in local dev).
  const response = await page.request.get('/api/trips');
  expect(response.ok(), 'GET /api/trips').toBeTruthy();
  const trips = (await response.json()) as { id: string; destination: string }[];
  const trip = trips.find((x) => x.destination === destination);
  expect(trip, `trip "${destination}" returned by API`).toBeTruthy();
  return trip!.id;
}

async function editTrip(page: Page, tripId: string, changes: { start?: string; end?: string; status?: string }) {
  await page.goto(`/trip/${tripId}`);
  await page.getByRole('button', { name: t('tripDetail.editButton') }).click();
  const form = dialog(page, 'tripForm.editTitle');
  if (changes.start) await form.locator('#trip-start-date').fill(changes.start);
  if (changes.end) await form.locator('#trip-end-date').fill(changes.end);
  if (changes.status) await form.locator('#trip-status').selectOption({ label: changes.status });
  await form.getByRole('button', { name: t('tripForm.save') }).click();
  await expectSaved(form);
}

// ---------------------------------------------------------------- scenario

test.beforeAll(async ({ request }) => {
  // Debug-only batch endpoints (same code as the scheduled functions).
  // Best effort: holidays need internet access to the public holiday API.
  for (const fn of ['ImportPublicHolidays', 'ImportSchoolHolidays']) {
    try {
      const response = await request.post(`${BATCH_URL}/api/${fn}`, { timeout: 60_000 });
      if (!response.ok()) console.warn(`[e2e] ${fn} returned ${response.status()}`);
    } catch (error) {
      console.warn(`[e2e] ${fn} unavailable, continuing without it:`, (error as Error).message);
    }
  }
});

test('happy path', async ({ page }) => {
  await test.step('1. configure travel constraints', async () => {
    await page.goto('/constraints');
    await page.locator('#max-days-per-month').fill('10');
    await page.locator('#planning-horizon-days').fill('180');
    await page.locator('#train-booking-threshold-days').fill('365');
    // Alerts for past trips: analyze trips ended at least 1 day ago.
    await page.locator('#a1-max-past-trip-age-days').fill('365');
    await page.locator('#a2-min-completion-delay-days').fill('1');
    // Lenient mode: constraint violations are warnings, never block the form.
    await page.getByRole('radio', { name: new RegExp(t('constraints.flexible')) }).check();
    await page.getByRole('button', { name: t('constraints.save'), exact: true }).click();
    await expect(page.getByText(t('constraints.saveSuccess'))).toBeVisible();
  });

  await test.step('2. configure fiscal rules', async () => {
    await page.goto('/fiscal-rules');
    await page.getByRole('button', { name: t('fiscalRuleList.createButton') }).click();
    const year = new Date().getFullYear();
    await page.locator('#fiscal-rule-start-date').fill(`${year}-01-01`);
    await page.locator('#fiscal-rule-end-date').fill(`${year + 2}-12-31`);
    await page.locator('#fiscal-rule-meal-allowance').fill('20');
    await page.locator('#fiscal-rule-meal-voucher-face-value').fill('10');
    await page.locator('#fiscal-rule-meal-voucher-employer-contribution-percentage').fill('50');
    await page.locator('#fiscal-rule-remote-work-allowance').fill('10');
    await page.locator('form button[type="submit"]').click();
    // A rule covering this period may already exist from a previous run (overlap rejected): then just cancel.
    try {
      await expect(page.locator('#fiscal-rule-start-date')).toBeHidden({ timeout: 5_000 });
    } catch {
      console.warn('[e2e] fiscal rule not saved (probably already exists), cancelling form');
      await page.getByRole('button', { name: t('common.cancel') }).click();
    }
  });

  await test.step('3. add personal leave', async () => {
    await page.goto('/personal-leaves');
    await page.getByRole('button', { name: t('personalLeave.addButton') }).click();
    const form = page.getByRole('dialog');
    await form.locator('#leave-start-date').fill(daysFromToday(100));
    await form.locator('#leave-end-date').fill(daysFromToday(104));
    await form.locator('#leave-type').selectOption({ index: 0 });
    await form.locator('#leave-label').fill(`E2E leave ${run}`);
    await form.locator('button[type="submit"]').click();
    await expectSaved(form);
    await expect(page.getByText(`E2E leave ${run}`)).toBeVisible();
  });

  await test.step('4. add train and hotel vouchers', async () => {
    await page.goto('/vouchers');
    for (const [code, categoryKey] of [
      [trainVoucher, 'voucher.category.train'],
      [hotelVoucher, 'voucher.category.hotel'],
    ] as const) {
      await page.getByRole('button', { name: t('voucher.addButton') }).click();
      await page.locator('#voucher-code').fill(code);
      await page.locator('#voucher-category').selectOption({ label: t(categoryKey) });
      await page.locator('#voucher-description').fill(`E2E ${code}`);
      await page.locator('#voucher-expiration-date').fill(daysFromToday(300));
      await page.getByRole('button', { name: t('voucher.form.create') }).click();
      await expect(page.getByText(code, { exact: true }).first()).toBeVisible();
    }
  });

  await test.step('5. plan a set of trips for the next months', async () => {
    // Trip A: accept a planning suggestion (first month to fill, first slot).
    await page.goto('/planning-dashboard');
    await page.getByRole('button', { name: t('planningDashboard.suggestSlots') }).first().click();
    await page.getByRole('button', { name: t('planningDashboard.acceptSuggestion') }).first().click();
    const form = dialog(page, 'tripForm.createTitle');
    await form.getByLabel(t('tripForm.destination')).fill(tripA);
    state.tripAStart = await form.locator('#trip-start-date').inputValue();
    state.tripAEnd = await form.locator('#trip-end-date').inputValue();
    expect(state.tripAStart, 'suggestion pre-fills start date').not.toBe('');
    await form.getByRole('button', { name: t('tripForm.save') }).click();
    await expectSaved(form);

    // Trips B and C: explicit dates in the next weeks.
    await createTripFromCalendar(page, tripB, daysFromToday(20), daysFromToday(22));
    await createTripFromCalendar(page, tripC, daysFromToday(30), daysFromToday(32));

    state.tripAId = await tripIdByDestination(page, tripA);
    state.tripBId = await tripIdByDestination(page, tripB);
    await tripIdByDestination(page, tripC);
  });

  await test.step('6. confirm trip A', async () => {
    await editTrip(page, state.tripAId, { status: t('tripStatus.confirmed') });
    await expect(page.getByRole('heading', { name: tripA })).toBeVisible();
    await expect(page.getByText(t('tripStatus.confirmed'), { exact: true }).first()).toBeVisible();
  });

  await test.step('7. train and hotel booking lists show trip A with vouchers', async () => {
    const lists = [
      ['/train-bookings', trainVoucher],
      ['/hotel-bookings', hotelVoucher],
    ] as const;
    for (const [url, code] of lists) {
      await page.goto(url);
      const item = page.getByRole('listitem').filter({ hasText: tripA });
      await expect(item).toBeVisible();
      await item.getByRole('button', { name: new RegExp(t('voucher.badge').replace(/[()]/g, '\\$&')) }).click();
      await expect(item.getByText(code, { exact: true }).first()).toBeVisible();
    }
  });

  await test.step('8. add train booking and hotel booking to trip A', async () => {
    await page.goto(`/trip/${state.tripAId}`);

    await page.getByRole('region', { name: t('tripDetail.trainBookingHeading') }).getByRole('button').click();
    const train = dialog(page, 'trainBookingForm.title');
    await train.locator('#tb-departure').fill('Paris Gare de Lyon');
    await train.locator('#tb-arrival').fill('Lyon Part-Dieu');
    await train.locator('#tb-departure-datetime').fill(dateTimeLocal(state.tripAStart, '08:00'));
    await train.locator('#tb-return-datetime').fill(dateTimeLocal(state.tripAEnd, '18:00'));
    await train.getByRole('button', { name: t('trainBookingForm.save') }).click();
    await expectSaved(train);
    await expect(page.getByText('Paris Gare de Lyon', { exact: true }).first()).toBeVisible();

    await page.getByRole('region', { name: t('tripDetail.hotelBookingHeading') }).getByRole('button').click();
    const hotel = dialog(page, 'hotelBookingForm.title');
    await hotel.locator('#hb-booking-date').fill(state.tripAStart);
    await hotel.locator('#hb-name').fill(`Hotel E2E ${run}`);
    await hotel.locator('#hb-address').fill('1 rue de la Republique, Lyon');
    await hotel.getByRole('button', { name: t('hotelBookingForm.save') }).click();
    await expectSaved(hotel);
    await expect(page.getByText(`Hotel E2E ${run}`, { exact: true }).first()).toBeVisible();

    // Trip A is no longer pending on the booking lists.
    for (const url of ['/train-bookings', '/hotel-bookings']) {
      await page.goto(url);
      await expect(page.getByRole('listitem').filter({ hasText: tripA })).toHaveCount(0);
    }
  });

  await test.step('9. add expenses to trip A', async () => {
    await page.goto(`/trip/${state.tripAId}`);
    const expenses: [string, string][] = [
      [t('expenseCategory.meal'), '25.50'],
      [t('expenseCategory.metroBus'), '3.20'],
    ];
    for (const [category, amount] of expenses) {
      await page.goto(`/trip/${state.tripAId}`);
      await page.getByRole('button', { name: t('tripDetail.addExpenseButton'), exact: true }).click();
      const form = dialog(page, 'expenseForm.createTitle');
      await form.locator('#expense-date').fill(state.tripAStart);
      await form.locator('#expense-category').selectOption({ label: category });
      await form.locator('#expense-amount').fill(amount);
      await form.locator('#expense-description').fill(`E2E ${category}`);
      await form.getByRole('button', { name: t('expenseForm.save') }).click();
      await expectSaved(form);
      // Saving navigates to the expense detail page.
      await expect(page).toHaveURL(/\/expense\//);
      await expect(page.getByText(`E2E ${category}`)).toBeVisible();
    }
  });

  await test.step('10. review the monthly expense summary', async () => {
    const [year, month] = state.tripAStart.split('-').map(Number);
    await page.goto('/expense-summary');
    await page.locator('#expense-summary-year-input').fill(String(year));
    await page.locator('#expense-summary-year-input').blur();
    await page.locator('#expense-summary-month-select').selectOption(String(month - 1));

    await expect(page.getByRole('heading', { name: t('expenseSummary.heading') })).toBeVisible();
    const mealCell = page.getByRole('button', {
      name: new RegExp(`${t('expenseSummary.detailsButton')}.*meal.*${state.tripAStart}`, 'i'),
    });
    await expect(mealCell).toBeVisible();
    await mealCell.click();
    const details = page.getByRole('dialog', { name: new RegExp(t('expenseSummary.detailsTitle')) });
    await expect(details.getByText(/25[.,]50/).first()).toBeVisible();
    await details.getByRole('button', { name: t('expenseSummary.closeDialog') }).click();
    await expect(details).toBeHidden();
  });

  await test.step('11. edit trip B so that alerts are raised', async () => {
    // Past, still "planned", no booking, no receipt -> several alerts once the batch runs.
    await editTrip(page, state.tripBId, { start: daysFromToday(-9), end: daysFromToday(-7) });
    await expect(page.getByRole('heading', { name: tripB })).toBeVisible();

    const response = await page.request.post(`${BATCH_URL}/api/DetectTripAnomalies`, { timeout: 60_000 });
    expect(response.ok(), 'POST DetectTripAnomalies').toBeTruthy();
  });

  await test.step('12. check alerts and mark them as handled', async () => {
    await page.goto('/');
    await page.getByRole('button', { name: /Open alerts/ }).click();
    const drawer = page.locator('#alerts-drawer');
    const alertsOfTripB = drawer.getByRole('article').filter({
      has: page.locator(`a[href^="/trip/${state.tripBId}"]`),
    });

    await expect(alertsOfTripB.first()).toBeVisible();
    await expect(alertsOfTripB.getByText(t('alerts.types.tripStillPlanned'))).toBeVisible();
    await expect(alertsOfTripB.getByText(t('alerts.types.missingBooking'))).toBeVisible();

    const total = await alertsOfTripB.count();
    for (let remaining = total; remaining > 0; remaining--) {
      await alertsOfTripB.first().getByRole('button', { name: t('alerts.handled') }).click();
      await expect(alertsOfTripB).toHaveCount(remaining - 1);
    }
    await expect(drawer.getByText(t('alerts.handledFeedback'))).toBeVisible();
  });
});
