import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideTranslateService } from '@ngx-translate/core';
import { signal } from '@angular/core';
import { vi } from 'vitest';
import { ReceiptDuplicateWarningComponent } from './receipt-duplicate-warning';
import { LocaleService } from '../../locale.service';
import { ReceiptDuplicateMatch } from '../receipt.model';

describe('ReceiptDuplicateWarningComponent', () => {
  const matches: ReceiptDuplicateMatch[] = [
    {
      receiptId: 'r1',
      expenseId: 'other-expense',
      fileName: 'invoice.pdf',
      uploadedAt: '2026-11-12T10:00:00Z',
      reason: 'sameFile',
    },
    {
      receiptId: 'r2',
      expenseId: 'current-expense',
      fileName: 'scan.pdf',
      uploadedAt: '2026-11-13T10:00:00Z',
      reason: 'sameFileName',
    },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTranslateService(),
        { provide: LocaleService, useValue: { currentLocale: signal('en') } },
      ],
    }).compileComponents();
  });

  function create() {
    const fixture = TestBed.createComponent(ReceiptDuplicateWarningComponent);
    fixture.componentRef.setInput('matches', matches);
    fixture.componentRef.setInput('currentExpenseId', 'current-expense');
    fixture.detectChanges();
    return fixture;
  }

  it('lists each existing receipt with its file name', () => {
    const fixture = create();
    const items = Array.from(fixture.nativeElement.querySelectorAll('li')) as HTMLElement[];

    expect(items).toHaveLength(2);
    expect(items[0].textContent).toContain('invoice.pdf');
    expect(items[1].textContent).toContain('scan.pdf');
  });

  it('links to the other expense only', () => {
    const fixture = create();
    const links = Array.from(fixture.nativeElement.querySelectorAll('a')) as HTMLAnchorElement[];

    expect(links).toHaveLength(1);
    expect(links[0].getAttribute('href')).toBe('/expense/other-expense');
  });

  it('emits one output per action button', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    const replace = vi.fn();
    const dismiss = vi.fn();
    component.replaceReceipt.subscribe(replace);
    component.dismissed.subscribe(dismiss);

    const buttons = fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>;
    buttons.forEach((button) => button.click());

    expect(replace).toHaveBeenCalledOnce();
    expect(dismiss).toHaveBeenCalledOnce();
  });
});
