import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { LocaleService } from '../../locale.service';
import { ReceiptDuplicateMatch } from '../receipt.model';

/**
 * Inline, non-blocking warning shown under a just-uploaded receipt when the user already
 * has a receipt with the same content or the same file name. The parent only renders it
 * when there are matches.
 */
@Component({
  selector: 'app-receipt-duplicate-warning',
  standalone: true,
  imports: [TranslatePipe, RouterLink],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './receipt-duplicate-warning.html',
})
export class ReceiptDuplicateWarningComponent {
  readonly matches = input.required<ReceiptDuplicateMatch[]>();
  /** Expense the new receipt was uploaded to: matches on it are not linked. */
  readonly currentExpenseId = input<string | null>(null);

  /** User chose to remove the receipt they just uploaded. */
  readonly replaceReceipt = output<void>();
  /** User confirmed the receipt is not a duplicate. */
  readonly dismissed = output<void>();

  private readonly localeService = inject(LocaleService);

  protected formatDate(value: string): string {
    return new Intl.DateTimeFormat(this.localeService.currentLocale(), {
      year: 'numeric',
      month: 'long',
      day: 'numeric',
    }).format(new Date(value));
  }
}
