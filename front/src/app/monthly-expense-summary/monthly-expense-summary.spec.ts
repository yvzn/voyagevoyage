import { convertToParamMap } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { provideMockStore } from '@ngrx/store/testing';
import { of } from 'rxjs';
import { selectPublicHolidays } from '../constraints/store/settings.selectors';
import { selectAllExpenses } from '../expense/store/expense.selectors';
import { selectAllFiscalRules } from '../fiscal-rule/store/fiscal-rule.selectors';
import { selectAllPersonalLeaves } from '../personal-leave/store/personal-leave.selectors';
import { selectAllTrips } from '../trip/store/trip.selectors';
import { MonthlyExpenseSummaryComponent } from './monthly-expense-summary';

describe('MonthlyExpenseSummaryComponent', () => {
  it('renders accessible context and missing-expense tooltips', async () => {
    await TestBed.configureTestingModule({
      imports: [MonthlyExpenseSummaryComponent],
      providers: [
        provideRouter([]),
        provideTranslateService(),
        provideMockStore({
          selectors: [
            { selector: selectAllTrips, value: [] },
            { selector: selectAllExpenses, value: [] },
            { selector: selectAllFiscalRules, value: [] },
            {
              selector: selectPublicHolidays,
              value: [
                {
                  id: 'holiday-1',
                  date: '2026-02-02',
                  name: 'Test holiday',
                  region: 'france-metropole',
                },
              ],
            },
            { selector: selectAllPersonalLeaves, value: [] },
          ],
        }),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { queryParamMap: convertToParamMap({ year: '2026', month: '1' }) },
            queryParamMap: of(convertToParamMap({ year: '2026', month: '1' })),
          },
        },
      ],
    }).compileComponents();

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      expenseSummary: {
        publicHolidayTooltip: 'Public holiday: {{name}}',
        personalLeaveTooltip: 'Personal leave: {{label}}',
        tripTooltip: '{{status}} trip: {{destination}}',
        missingExpenseTooltip: 'No expense recorded — review required',
      },
      leaveType: { annual: 'Annual leave', sick: 'Sick leave', other: 'Other leave' },
      tripStatus: { planned: 'Planned', confirmed: 'Confirmed', cancelled: 'Cancelled' },
    });
    translate.use('en');

    const fixture = TestBed.createComponent(MonthlyExpenseSummaryComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const element = fixture.nativeElement as HTMLElement;
    const holiday = element.querySelector<HTMLButtonElement>(
      'button[aria-label="Public holiday: Test holiday"]',
    );
    const missing = element.querySelector<HTMLButtonElement>(
      'button[aria-label="No expense recorded — review required"]',
    );

    expect(holiday?.title).toBe('Public holiday: Test holiday');
    expect(holiday?.querySelector('[role="tooltip"]')?.textContent?.trim()).toBe(
      'Public holiday: Test holiday',
    );
    expect(missing).toBeTruthy();

    holiday?.click();
    fixture.detectChanges();
    expect(holiday?.querySelector('[role="tooltip"]')?.classList).toContain('visible');

    document.body.click();
    fixture.detectChanges();
    expect(holiday?.querySelector('[role="tooltip"]')?.classList).not.toContain('visible');

    holiday?.click();
    fixture.detectChanges();
    expect(holiday?.querySelector('[role="tooltip"]')?.classList).toContain('visible');
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(holiday?.querySelector('[role="tooltip"]')?.classList).not.toContain('visible');
  });
});
