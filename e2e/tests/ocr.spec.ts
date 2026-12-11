import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';
import { OCR_URL } from '../playwright.config';
import { daysFromToday } from '../support/dates';
import { t } from '../support/i18n';

/**
 * Receipt OCR cross-check, kept out of the happy path because the OCR function app
 * is opt-in (Windows only, `VOYAGEVOYAGE_OCR=1` on the AppHost).
 *
 * Skipped when the OCR function does not answer on OCR_URL. Set E2E_OCR=1 to make
 * the test fail instead of skipping (e.g. when OCR is expected to be running).
 */
const run = Date.now().toString(36).toUpperCase();
const destination = `E2E-OCR-${run}`;

// Restaurant receipt from the OCR test samples: total 15,00 €.
const receipt = fileURLToPath(new URL('../../ocr/test/samples/Repas 15,00.png', import.meta.url));
const receiptAmount = /15[.,]00/;
const enteredAmount = 99;

async function ocrIsUp(): Promise<boolean> {
  try {
    const response = await fetch(`${OCR_URL}/api/Health`, { signal: AbortSignal.timeout(5_000) });
    return response.ok;
  } catch {
    return false;
  }
}

test('meal receipt that does not match its expense raises an OCR warning', async ({ page }) => {
  const up = await ocrIsUp();
  if (process.env.E2E_OCR === '1') {
    expect(up, `OCR function expected at ${OCR_URL}`).toBeTruthy();
  } else {
    test.skip(!up, `OCR function not reachable at ${OCR_URL} (start the AppHost with VOYAGEVOYAGE_OCR=1)`);
  }

  const date = daysFromToday(-3);
  let expenseId = '';

  await test.step('create a trip with a meal expense whose amount differs from the receipt', async () => {
    // Setup through the API: only the receipt upload is under test here.
    const tripResponse = await page.request.post('/api/trips', {
      data: { destination, startDate: date, endDate: date, status: 'confirmed' },
    });
    expect(tripResponse.ok(), 'POST /api/trips').toBeTruthy();
    const trip = (await tripResponse.json()) as { id: string };

    const expenseResponse = await page.request.post(`/api/trips/${trip.id}/expenses`, {
      data: { date, category: 'meal', amount: enteredAmount, description: `E2E OCR ${run}` },
    });
    expect(expenseResponse.ok(), 'POST /api/trips/{id}/expenses').toBeTruthy();
    expenseId = ((await expenseResponse.json()) as { id: string }).id;
  });

  const warning = page.getByRole('alert').filter({ hasText: t('receipt.ocrCheck.title') });

  await test.step('upload the receipt and see the amount mismatch', async () => {
    await page.goto(`/expense/${expenseId}`);
    await page.getByLabel(t('receipt.uploadButton')).setInputFiles(receipt);

    // OCR runs during the upload request: allow for Tesseract on a cold function host.
    await expect(warning, 'OCR warning (is the server configured with Ocr:BaseUrl?)').toBeVisible({ timeout: 60_000 });
    const amountRow = warning.getByRole('row').filter({ hasText: t('receipt.ocrCheck.field.amount') });
    await expect(amountRow).toContainText(String(enteredAmount));
    await expect(amountRow).toContainText(receiptAmount);
  });

  await test.step('dismiss the warning', async () => {
    await warning.getByRole('button', { name: t('receipt.ocrCheck.dismiss') }).click();
    await expect(warning).toBeHidden();
  });
});
