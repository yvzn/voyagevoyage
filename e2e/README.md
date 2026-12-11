# E2E tests (Playwright)

Happy-path scenario, plus an optional receipt OCR check, against the running stack (Aspire AppHost):

| service | url |
| ------- | --- |
| front   | http://localhost:4200 |
| batch   | http://localhost:7137 (functions are plain HTTP triggers; local host ignores function keys) |
| ocr     | http://localhost:7138 (optional, Windows only: start the AppHost with `$env:VOYAGEVOYAGE_OCR="1"`) |

```powershell
# terminal 1: start the stack (from /apphost)
aspire run

# terminal 2
cd e2e
npm install
npm run install:browsers   # or skip and use an installed browser: $env:E2E_CHANNEL="msedge"
npm test            # or: npm run test:headed / npm run test:ui
npm run report      # open last HTML report
```

Override URLs with `E2E_FRONT_URL` / `E2E_BATCH_URL` / `E2E_OCR_URL`.

## Notes

- One serial spec (`tests/happy-path.spec.ts`), one `test.step` per scenario bullet.
- `tests/ocr.spec.ts` is separate because OCR is not always running: it is skipped when the OCR function
  does not answer on `E2E_OCR_URL`. Set `$env:E2E_OCR="1"` to make it fail instead of skipping.
  It uploads `ocr/test/samples/Repas 15,00.png` to a 99.00 meal expense and expects the amount mismatch warning.
- UI strings come from `front/public/i18n/en.json` via `support/i18n.ts` (`t('key')`), the app starts in English.
- Data is suffixed with a per-run id; nothing is cleaned up (dev DB persists). Re-running is safe,
  except a fiscal rule overlapping an existing one is rejected by the API: the step then just cancels the form.
- Holidays import (`ImportPublicHolidays`, `ImportSchoolHolidays`) is best effort in `beforeAll` (needs internet).
- Alerts: trip B is edited to past dates, then `DetectTripAnomalies` is called on the batch app.
