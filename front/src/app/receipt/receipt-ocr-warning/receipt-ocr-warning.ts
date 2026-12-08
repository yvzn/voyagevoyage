import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { LocaleService } from '../../locale.service';
import { ReceiptOcrMismatch } from '../receipt.model';

/**
 * Inline, non-blocking warning shown under a just-uploaded receipt when the OCR read
 * a date or amount that differs from the expense. Silent when everything matches:
 * the parent only renders it when there are mismatches.
 */
@Component({
  selector: 'app-receipt-ocr-warning',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './receipt-ocr-warning.html',
})
export class ReceiptOcrWarningComponent {
  readonly mismatches = input.required<ReceiptOcrMismatch[]>();

  /** User chose to correct the expense values. */
  readonly fixExpense = output<void>();
  /** User chose to replace the receipt (wrong file). */
  readonly replaceReceipt = output<void>();
  /** User confirmed the expense is correct. */
  readonly dismissed = output<void>();

  private readonly localeService = inject(LocaleService);

  protected format(mismatch: ReceiptOcrMismatch, value: string): string {
    const locale = this.localeService.currentLocale();
    if (mismatch.field === 'amount') {
      return new Intl.NumberFormat(locale, { style: 'currency', currency: 'EUR' }).format(Number(value));
    }
    const [year, month, day] = value.split('-').map(Number);
    return new Intl.DateTimeFormat(locale, { year: 'numeric', month: 'long', day: 'numeric' }).format(
      new Date(year, month - 1, day),
    );
  }
}
