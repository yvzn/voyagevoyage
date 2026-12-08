import { TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { signal } from '@angular/core';
import { vi } from 'vitest';
import { ReceiptOcrWarningComponent } from './receipt-ocr-warning';
import { LocaleService } from '../../locale.service';
import { ReceiptOcrMismatch } from '../receipt.model';

describe('ReceiptOcrWarningComponent', () => {
  const mismatches: ReceiptOcrMismatch[] = [
    { field: 'date', expenseValue: '2026-11-12', receiptValue: '2026-11-13' },
    { field: 'amount', expenseValue: '24.50', receiptValue: '42.50' },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      providers: [
        provideTranslateService(),
        { provide: LocaleService, useValue: { currentLocale: signal('en') } },
      ],
    }).compileComponents();
  });

  function create() {
    const fixture = TestBed.createComponent(ReceiptOcrWarningComponent);
    fixture.componentRef.setInput('mismatches', mismatches);
    fixture.detectChanges();
    return fixture;
  }

  it('shows the expense and receipt values side by side', () => {
    const fixture = create();
    const rows = Array.from(fixture.nativeElement.querySelectorAll('tbody tr')) as HTMLElement[];

    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('November 12, 2026');
    expect(rows[0].textContent).toContain('November 13, 2026');
    expect(rows[1].textContent).toContain('€24.50');
    expect(rows[1].textContent).toContain('€42.50');
  });

  it('emits one output per action button', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    const fix = vi.fn();
    const replace = vi.fn();
    const dismiss = vi.fn();
    component.fixExpense.subscribe(fix);
    component.replaceReceipt.subscribe(replace);
    component.dismissed.subscribe(dismiss);

    const buttons = fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>;
    buttons.forEach((button) => button.click());

    expect(fix).toHaveBeenCalledOnce();
    expect(replace).toHaveBeenCalledOnce();
    expect(dismiss).toHaveBeenCalledOnce();
  });
});
