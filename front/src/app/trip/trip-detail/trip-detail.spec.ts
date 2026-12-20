import { TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { provideMockStore, MockStore } from '@ngrx/store/testing';
import { provideRouter } from '@angular/router';
import { Router } from '@angular/router';
import { convertToParamMap, ActivatedRoute } from '@angular/router';
import { By } from '@angular/platform-browser';
import { BehaviorSubject, of } from 'rxjs';
import { vi } from 'vitest';
import { TripDetailComponent } from './trip-detail';
import { ExpenseFormComponent } from '../../expense/expense-form/expense-form';
import { Trip, TripStatus } from '../trip.model';
import { ApiStatus } from '../store/trip.reducer';
import { selectAllTrips, selectTripsDeleteStatus } from '../store/trip.selectors';
import { selectTripsCreateStatus, selectTripsUpdateStatus } from '../store/trip.selectors';
import { selectTripsLoadByIdStatus } from '../store/trip.selectors';
import { TripActions } from '../store/trip.actions';
import { selectConstraints } from '../../constraints/store/settings.selectors';
import {
  selectAllExpenses,
  selectExpensesCreateStatus,
  selectExpensesLastCreatedExpenseId,
  selectExpensesLoadStatus,
  selectExpensesUpdateStatus,
  selectExpectedExpenses,
  selectExpectedExpensesLoadStatus,
  selectExpectedExpensesTripId,
} from '../../expense/store/expense.selectors';
import {
  Expense,
  ExpenseCategory,
  ExpectedExpensesResponse,
} from '../../expense/expense.model';
import {
  selectReceiptsByExpenseId,
  selectUploadStatus,
  selectDeleteStatus,
} from '../../receipt/store/receipt.reducer';
import { ReceiptActions } from '../../receipt/store/receipt.actions';

const EN_TRANSLATIONS = {
  tripDetail: {
    backToCalendar: 'Back to calendar',
    startDate: 'Start date',
    endDate: 'End date',
    editButton: 'Edit',
    deleteButton: 'Delete',
    deleting: 'Deleting…',
    deleteConfirmMessage: 'Are you sure you want to delete this trip? This action cannot be undone.',
    deleteConfirmButton: 'Confirm deletion',
    deleteCancelButton: 'Cancel',
    deleteError: 'An error occurred while deleting the trip. Please try again.',
    lifecycle: {
      upcoming: { title: 'Travel readiness', description: 'Check your travel arrangements before you leave.' },
      inProgress: { title: 'Trip in progress', description: 'Quickly access the travel details and confirmations you need during your trip.' },
      reconciliation: { title: 'Expense reconciliation', description: 'Review expected expenses and add anything still missing.' },
      completed: { title: 'Trip complete', description: 'All expected expenses are accounted for. This trip is ready to keep as a record.' },
      checkingExpenses: 'Checking expected expenses…',
      confirmationsAvailableOne: '{{count}} booking confirmation available',
      missingExpensesOne: '{{missing}} expected expense still needs attention',
      travelReadiness: '{{booked}} of {{total}} travel arrangements booked',
      confirmationsAvailable: '{{count}} booking confirmations available',
      viewConfirmations: 'View booking confirmations',
      missingExpenses: '{{missing}} expected expenses still need attention',
      expenseChecklistUnavailable: 'The expected-expense checklist is not available. You can still add expenses below.',
    },
    expensesHeading: 'Expenses',
    addExpenseButton: 'Add expense',
    receiptIndicatorLabel: 'Expense has a receipt attached',
    receiptAttached: 'Receipt attached',
    alertedExpenseStatus: 'Alert',
    expectedExpenseEntered: 'Entered',
    additionalExpenseStatus: 'Expense',
    noExpenses: 'No expenses recorded for this trip.',
    expectedExpensesCovered: '{{covered}} of {{total}} expected expenses covered',
    expectedExpensesMissing: '{{missing}} missing',
    expectedExpensesAllCovered: 'All covered',
    expectedExpensesProgress: '{{covered}} of {{total}} expected expenses covered',
    expectedForTrip: 'Expected for this trip: {{categories}}, based on your bookings and usual expenses.',
    expectedDayComplete: '{{covered}} of {{total}} · complete',
    expectedDayMissing: '{{covered}} of {{total}} · {{missing}} missing',
    expectedExpenseNotEntered: 'Not entered yet',
    enterExpectedExpenseAmount: 'Enter amount',
    markNoExpense: 'No expense',
    expectedExpenseEditing: 'Entering expense',
    cancelExpectedExpenseEntry: 'Cancel',
    expectedExpenseMarkedNone: 'Marked as no expense',
    undoNoExpense: 'Undo',
    otherDates: 'Other dates',
    expectedCategory: {
      train: 'train',
      hotel: 'hotel',
      meal: 'meals',
      metroBus: 'local transport',
      other: 'other expenses',
    },
    notFound: 'Trip not found.',
  },
  tripStatus: {
    planned: 'Planned',
    confirmed: 'Confirmed',
    cancelled: 'Cancelled',
  },
  tripForm: {
    createTitle: 'New trip',
    editTitle: 'Edit trip',
    destination: 'Destination',
    destinationRequired: 'Destination is required.',
    startDate: 'Start date',
    endDate: 'End date',
    endBeforeStart: 'End date must be on or after the start date.',
    status: 'Status',
    save: 'Save',
    saving: 'Saving…',
    cancel: 'Cancel',
    saveError: 'An error occurred while saving the trip. Please try again.',
    constraintWarning: 'The selected dates do not comply with your travel constraints.',
    constraintError: 'The selected dates violate your mandatory travel constraints.',
  },
  expenseForm: {
    createTitle: 'New expense',
    editTitle: 'Edit expense',
    date: 'Date',
    dateRequired: 'Date is required.',
    category: 'Category',
    amount: 'Amount',
    amountRequired: 'Amount must be greater than 0.',
    description: 'Description',
    save: 'Save',
    saving: 'Saving…',
    cancel: 'Cancel',
    saveError: 'An error occurred while saving the expense. Please try again.',
  },
  expenseCategory: {
    train: 'Train',
    hotel: 'Hotel',
    meal: 'Meal',
    metroBus: 'Metro / Bus',
    other: 'Other',
  },
  receipt: {
    heading: 'Receipts',
    uploadButton: 'Add a receipt',
    uploading: 'Uploading…',
    uploadHint: 'PDF, JPEG, PNG, etc. — 10 MB max.',
    downloadButton: 'Download',
    deleteButton: 'Delete',
    empty: 'No receipts attached.',
    listLabel: 'Attached receipts',
    uploadError: 'An error occurred while uploading the receipt. Please try again.',
    deleteError: 'An error occurred while deleting the receipt. Please try again.',
  },
};

const MOCK_TRIP: Trip = {
  id: 'trip-1',
  destination: 'Lyon',
  startDate: '2026-06-10',
  endDate: '2026-06-12',
  status: TripStatus.Planned,
};

const MOCK_TRIP_WITH_BOOKINGS: Trip = {
  ...MOCK_TRIP,
  trainBooking: {
    departure: 'Paris',
    arrival: 'Lyon',
    departureDateTime: '2026-06-10T08:30:00Z',
  },
  hotelBooking: {
    bookingDate: '2026-05-05',
    hotelName: 'Hotel Lumière',
    hotelAddress: '1 Rue de Lyon, 69000 Lyon',
  },
};

function expectedForExpense(expense: Expense): ExpectedExpensesResponse {
  return {
    summary: { total: 1, covered: 1, missing: 0 },
    days: [{
      date: expense.date,
      role: 'first',
      slots: [{
        slotId: 'expected-slot-1',
        category: expense.category,
        detail: expense.description,
        state: 'done',
        expenseId: expense.id,
      }],
    }],
  };
}

function dateOffsetFromToday(offset: number): string {
  const date = new Date();
  date.setDate(date.getDate() + offset);
  return [
    date.getFullYear(),
    String(date.getMonth() + 1).padStart(2, '0'),
    String(date.getDate()).padStart(2, '0'),
  ].join('-');
}

async function renderTripDetails(
  trip: Trip,
  expenses: Expense[] = [],
  expectedExpenses: ExpectedExpensesResponse | null = null,
) {
  const store = TestBed.inject(MockStore);
  store.overrideSelector(selectAllTrips, [trip]);
  store.overrideSelector(selectAllExpenses, expenses);
  store.overrideSelector(selectExpectedExpenses, expectedExpenses);
  store.overrideSelector(selectExpectedExpensesTripId, expectedExpenses ? trip.id : null);
  store.overrideSelector(selectExpectedExpensesLoadStatus, expectedExpenses ? 'success' : 'idle');
  store.refreshState();

  const fixture = TestBed.createComponent(TripDetailComponent);
  fixture.detectChanges();
  await fixture.whenStable();
  return fixture;
}

function sectionOrder(root: HTMLElement): string[] {
  const ids = ['train-booking-heading', 'hotel-booking-heading', 'booking-confirmations-heading', 'expenses-heading'];
  return Array.from(root.querySelectorAll('section[aria-labelledby]'))
    .map((section) => section.getAttribute('aria-labelledby') ?? '')
    .filter((id) => ids.includes(id));
}

let alertQueryParamMap = new BehaviorSubject(convertToParamMap({}));

// JSDOM does not implement HTMLDialogElement.showModal(); stub it globally
beforeEach(() => {
  HTMLDialogElement.prototype.showModal = () => {};
});

async function setupModule(
  trips: Trip[] = [MOCK_TRIP],
  tripId = 'trip-1',
  expenses: Expense[] = [],
  receiptsByExpenseId: Record<string, unknown[]> = {},
  expectedExpenses: ExpectedExpensesResponse | null = null,
): Promise<MockStore> {
  alertQueryParamMap = new BehaviorSubject(convertToParamMap({}));
  await TestBed.configureTestingModule({
    imports: [TripDetailComponent],
    providers: [
      provideTranslateService(),
      provideRouter([]),
      {
        provide: ActivatedRoute,
        useValue: {
          paramMap: of(convertToParamMap({ id: tripId })),
          queryParamMap: alertQueryParamMap,
        },
      },
      provideMockStore({
        selectors: [
          { selector: selectAllTrips, value: trips },
          { selector: selectTripsDeleteStatus, value: 'idle' as ApiStatus },
          { selector: selectTripsCreateStatus, value: 'idle' as ApiStatus },
          { selector: selectTripsUpdateStatus, value: 'idle' as ApiStatus },
          { selector: selectTripsLoadByIdStatus, value: 'success' as ApiStatus },
          { selector: selectConstraints, value: null },
          { selector: selectAllExpenses, value: expenses },
          { selector: selectExpensesLoadStatus, value: 'idle' as ApiStatus },
          { selector: selectExpectedExpenses, value: expectedExpenses },
          { selector: selectExpectedExpensesTripId, value: expectedExpenses ? tripId : null },
          { selector: selectExpectedExpensesLoadStatus, value: expectedExpenses ? 'success' as ApiStatus : 'idle' as ApiStatus },
          { selector: selectExpensesCreateStatus, value: 'idle' as ApiStatus },
          { selector: selectExpensesUpdateStatus, value: 'idle' as ApiStatus },
          { selector: selectExpensesLastCreatedExpenseId, value: null },
          { selector: selectReceiptsByExpenseId, value: receiptsByExpenseId },
          { selector: selectUploadStatus, value: 'idle' as ApiStatus },
          { selector: selectDeleteStatus, value: 'idle' as ApiStatus },
        ],
      }),
    ],
  }).compileComponents();

  const translate = TestBed.inject(TranslateService);
  translate.setTranslation('en', EN_TRANSLATIONS);
  translate.use('en');

  return TestBed.inject(MockStore);
}

describe('TripDetailComponent — trip found', () => {
  beforeEach(async () => {
    await setupModule();
  });

  it('should create', () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should display trip destination as heading', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const heading = compiled.querySelector('h1');
    expect(heading?.textContent?.trim()).toBe('Lyon');
  });

  it('should display trip start and end dates in locale format', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const text = compiled.textContent ?? '';
    // Dates are formatted with Intl.DateTimeFormat — check they contain the year at minimum
    expect(text).toContain('2026');
    // Raw ISO strings should not appear
    expect(text).not.toContain('2026-06-10');
    expect(text).not.toContain('2026-06-12');
  });

  it('should display the trip status badge', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const text = compiled.textContent ?? '';
    expect(text).toContain('Planned');
  });

  it('should prioritize booking readiness before travel and keep every section available', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(1),
      endDate: dateOffsetFromToday(3),
    };
    const fixture = await renderTripDetails(trip);
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('#trip-lifecycle-heading')?.textContent?.trim()).toBe('Travel readiness');
    expect(compiled.textContent).toContain('0 of 2 travel arrangements booked');
    expect(sectionOrder(compiled)).toEqual(['train-booking-heading', 'hotel-booking-heading', 'booking-confirmations-heading', 'expenses-heading']);
    // Card keeps only status: the booking sections below carry the actions.
    expect(compiled.querySelector('#trip-lifecycle-heading')?.closest('section')?.querySelectorAll('button').length).toBe(0);
    expect(compiled.querySelector('#trip-lifecycle-heading')?.closest('section')?.querySelectorAll('[role="progressbar"]').length).toBe(1);
  });

  it('should prioritize confirmations while the trip is in progress', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(0),
      endDate: dateOffsetFromToday(1),
    };
    const fixture = await renderTripDetails(trip);
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('#trip-lifecycle-heading')?.textContent?.trim()).toBe('Trip in progress');
    expect(compiled.textContent).toContain('0 booking confirmations available');
    expect(sectionOrder(compiled)).toEqual(['booking-confirmations-heading', 'train-booking-heading', 'hotel-booking-heading', 'expenses-heading']);
    expect(compiled.querySelector('#expenses-heading')).toBeTruthy();
  });

  it('should prioritize expense reconciliation after the trip when expected expenses are missing', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(-2),
      endDate: dateOffsetFromToday(-1),
    };
    const fixture = await renderTripDetails(trip, [], {
      summary: { total: 1, covered: 0, missing: 1 },
      days: [{
        date: trip.startDate,
        role: 'first',
        slots: [{
          slotId: 'expected-slot-1',
          category: ExpenseCategory.Train,
          detail: 'Train',
          state: 'missing',
          expenseId: null,
        }],
      }],
    });
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('#trip-lifecycle-heading')?.textContent?.trim()).toBe('Expense reconciliation');
    expect(compiled.textContent).toContain('1 expected expense still needs attention');
    // No duplicate progress bar, list or button in the card: the expenses checklist has them.
    expect(compiled.querySelector('#trip-lifecycle-heading')?.closest('section')?.querySelector('[role="progressbar"]')).toBeNull();
    expect(compiled.querySelector('#trip-lifecycle-heading')?.closest('section')?.querySelector('li')).toBeNull();
    expect(compiled.querySelector('#trip-lifecycle-heading')?.closest('section')?.querySelector('button')).toBeNull();
    expect(sectionOrder(compiled)).toEqual(['expenses-heading', 'train-booking-heading', 'hotel-booking-heading', 'booking-confirmations-heading']);
  });

  it('should show a completed summary only when a past trip has covered expected expenses', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(-2),
      endDate: dateOffsetFromToday(-1),
    };
    const expense: Expense = {
      id: 'expense-1',
      tripId: trip.id,
      date: trip.startDate,
      category: ExpenseCategory.Train,
      amount: 25,
      description: 'Train',
    };
    const fixture = await renderTripDetails(trip, [expense], expectedForExpense(expense));
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('#trip-lifecycle-heading')?.textContent?.trim()).toBe('Trip complete');
    expect(compiled.querySelector('#trip-lifecycle-heading')?.closest('section')?.querySelector('[role="progressbar"]')).toBeNull();
    expect(sectionOrder(compiled)).toEqual(['expenses-heading', 'train-booking-heading', 'hotel-booking-heading', 'booking-confirmations-heading']);
    expect(compiled.querySelector('#expenses-heading')).toBeTruthy();
    expect(compiled.querySelector('#train-booking-heading')).toBeTruthy();
    expect(compiled.querySelector('#booking-confirmations-heading')).toBeTruthy();
  });

  it('should not claim the checklist is unavailable while it is still loading for a past trip', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(-2),
      endDate: dateOffsetFromToday(-1),
    };
    const fixture = await renderTripDetails(trip);
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.textContent).toContain('Checking expected expenses');
    expect(compiled.textContent).not.toContain('checklist is not available');
  });

  it('should use plural wording when there are no booking confirmations', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(0),
      endDate: dateOffsetFromToday(1),
    };
    const fixture = await renderTripDetails(trip);
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.textContent).toContain('0 booking confirmations available');
  });

  it('should focus the confirmations heading from the in-progress shortcut', async () => {
    const trip = {
      ...MOCK_TRIP,
      startDate: dateOffsetFromToday(0),
      endDate: dateOffsetFromToday(1),
    };
    const fixture = await renderTripDetails(trip);
    const compiled = fixture.nativeElement as HTMLElement;
    const heading = compiled.querySelector('#booking-confirmations-heading') as HTMLElement;
    heading.scrollIntoView = vi.fn();
    const button = Array.from(compiled.querySelectorAll('button')).find((b) => b.textContent?.includes('View booking confirmations'));

    expect(compiled.querySelector('a[href="#booking-confirmations-heading"]')).toBeNull();
    button?.click();

    expect(heading.scrollIntoView).toHaveBeenCalled();
    expect(document.activeElement).toBe(heading);
  });

  it('should have a back to calendar link', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const links = Array.from(compiled.querySelectorAll('a'));
    const backLink = links.find((a) => a.textContent?.includes('Back to calendar'));
    expect(backLink).toBeTruthy();
  });

  it('should display an edit button', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(compiled.querySelectorAll('button'));
    const editBtn = buttons.find((b) => b.textContent?.includes('Edit'));
    expect(editBtn).toBeTruthy();
  });

  it('should display a delete button', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(compiled.querySelectorAll('button'));
    const deleteBtn = buttons.find((b) => b.textContent?.includes('Delete'));
    expect(deleteBtn).toBeTruthy();
  });

  it('should display the expenses section', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const heading = compiled.querySelector('#expenses-heading');
    expect(heading?.textContent?.trim()).toBe('Expenses');
  });

  it('should display the no expenses message', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const text = compiled.textContent ?? '';
    expect(text).toContain('No expenses recorded for this trip.');
  });

  it('should sort expense items by date ascending', async () => {
    const store = TestBed.inject(MockStore);
    const expenses: Expense[] = [
      {
        id: 'expense-2',
        tripId: 'trip-1',
        date: '2026-06-12',
        category: ExpenseCategory.Train,
        amount: 25,
        description: 'Later trip',
      },
      {
        id: 'expense-1',
        tripId: 'trip-1',
        date: '2026-06-10',
        category: ExpenseCategory.Hotel,
        amount: 120,
        description: 'Earlier trip',
      },
    ];

    store.overrideSelector(selectAllExpenses, expenses);
    store.refreshState();

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const listItems = Array.from(
      fixture.nativeElement.querySelectorAll('section[aria-labelledby="expenses-heading"] ul button'),
    ) as HTMLElement[];
    expect(listItems[0]?.textContent).toContain('Earlier trip');
    expect(listItems[1]?.textContent).toContain('Later trip');
  });

  it('should dispatch receipt loads for trip expenses when the trip is displayed', async () => {
    const store = TestBed.inject(MockStore);
    const dispatchSpy = vi.spyOn(store, 'dispatch');
    const expenses: Expense[] = [
      {
        id: 'expense-1',
        tripId: 'trip-1',
        date: '2026-06-10',
        category: ExpenseCategory.Other,
        amount: 15,
        description: 'Luggage',
      },
      {
        id: 'expense-2',
        tripId: 'trip-1',
        date: '2026-06-11',
        category: ExpenseCategory.Meal,
        amount: 25,
        description: 'Dinner',
      },
    ];

    store.overrideSelector(selectAllExpenses, expenses);
    store.refreshState();

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(dispatchSpy).toHaveBeenCalledWith(
      ReceiptActions.loadReceiptsForExpense({ expenseId: 'expense-1' }),
    );
    expect(dispatchSpy).toHaveBeenCalledWith(
      ReceiptActions.loadReceiptsForExpense({ expenseId: 'expense-2' }),
    );
  });

  it('should show a receipt indicator when an expense has an attached receipt', async () => {
    const store = TestBed.inject(MockStore);
    const expenses: Expense[] = [
      {
        id: 'expense-1',
        tripId: 'trip-1',
        date: '2026-06-10',
        category: ExpenseCategory.Other,
        amount: 15,
        description: 'Luggage',
      },
    ];
    const receiptsByExpenseId = {
      'expense-1': [{ id: 'receipt-1', fileName: 'receipt.pdf', contentType: 'application/pdf' }],
    } as any;

    store.overrideSelector(selectAllExpenses, expenses);
    store.overrideSelector(selectReceiptsByExpenseId, receiptsByExpenseId);
    store.overrideSelector(selectExpectedExpenses, expectedForExpense(expenses[0]));
    store.overrideSelector(selectExpectedExpensesTripId, 'trip-1');
    store.overrideSelector(selectExpectedExpensesLoadStatus, 'success');
    store.refreshState();

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const receiptIndicator = fixture.nativeElement.querySelector('[aria-label="Expense has a receipt attached"]');
    expect(receiptIndicator).toBeTruthy();
  });

  it('should highlight the expense identified by an alert query parameter', async () => {
    const expenses: Expense[] = [{
      id: 'expense-1',
      tripId: 'trip-1',
      date: '2026-06-10',
      category: ExpenseCategory.Other,
      amount: 15,
      description: 'Luggage',
    }];
    const receiptsByExpenseId = {
      'expense-1': [{
        id: 'receipt-1',
        linkedEntityType: 'expense' as const,
        linkedEntityId: 'expense-1',
        fileName: 'receipt.pdf',
        contentType: 'application/pdf',
        uploadedAt: '2026-06-10T12:00:00Z',
      }],
    };
    const store = TestBed.inject(MockStore);
    store.overrideSelector(selectAllExpenses, expenses);
    store.overrideSelector(selectReceiptsByExpenseId, receiptsByExpenseId);
    store.overrideSelector(selectExpectedExpenses, expectedForExpense(expenses[0]));
    store.overrideSelector(selectExpectedExpensesTripId, 'trip-1');
    store.overrideSelector(selectExpectedExpensesLoadStatus, 'success');
    store.refreshState();
    alertQueryParamMap.next(convertToParamMap({ expenseId: 'expense-1' }));

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const alertIndicator = fixture.nativeElement.querySelector('.bg-rose-50');
    expect(alertIndicator).toBeTruthy();
    expect(alertIndicator.classList.contains('bg-rose-50')).toBe(true);
    const expenseRow = alertIndicator.closest('button');
    expect(expenseRow?.classList.contains('bg-rose-50')).toBe(false);
    expect(expenseRow?.textContent).toContain('Alert');
    expect(expenseRow?.classList.contains('grid-cols-[2rem_minmax(0,1fr)_5rem]')).toBe(true);
    expect(
      expenseRow?.querySelector('[aria-label="Expense has a receipt attached"]')
        ?.compareDocumentPosition(alertIndicator) & Node.DOCUMENT_POSITION_PRECEDING,
    ).toBeTruthy();
  });

  it('should highlight an expense when an alert only identifies its receipt', async () => {
    const expenses: Expense[] = [{
      id: 'expense-1',
      tripId: 'trip-1',
      date: '2026-06-10',
      category: ExpenseCategory.Other,
      amount: 15,
      description: 'Luggage',
    }];
    const receiptsByExpenseId = {
      'expense-1': [{
        id: 'receipt-1',
        linkedEntityType: 'expense' as const,
        linkedEntityId: 'expense-1',
        fileName: 'receipt.pdf',
        contentType: 'application/pdf',
        uploadedAt: '2026-06-10T12:00:00Z',
      }],
    };
    const store = TestBed.inject(MockStore);
    store.overrideSelector(selectAllExpenses, expenses);
    store.overrideSelector(selectReceiptsByExpenseId, receiptsByExpenseId);
    store.overrideSelector(selectExpectedExpenses, expectedForExpense(expenses[0]));
    store.overrideSelector(selectExpectedExpensesTripId, 'trip-1');
    store.overrideSelector(selectExpectedExpensesLoadStatus, 'success');
    store.refreshState();
    alertQueryParamMap.next(convertToParamMap({ receiptId: 'receipt-1' }));

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.bg-rose-50')).toBeTruthy();
    expect(fixture.nativeElement.textContent).toContain('Alert');
  });

  it('should count a No expense choice as covered and allow undo', async () => {
    const expected: ExpectedExpensesResponse = {
      summary: { total: 1, covered: 0, missing: 1 },
      days: [{
        date: '2026-06-10',
        role: 'first',
        slots: [{
          slotId: 'meal-slot',
          category: ExpenseCategory.Meal,
          detail: '',
          state: 'missing',
          expenseId: null,
        }],
      }],
    };
    const store = TestBed.inject(MockStore);
    store.overrideSelector(selectExpectedExpenses, expected);
    store.overrideSelector(selectExpectedExpensesTripId, 'trip-1');
    store.overrideSelector(selectExpectedExpensesLoadStatus, 'success');
    store.refreshState();
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const expectedRow = fixture.nativeElement.querySelector('li.grid');
    expect(expectedRow.querySelector('.bg-amber-50')).toBeTruthy();
    expect(expectedRow.textContent).toContain('Not entered yet');

    const buttons = Array.from(fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[];
    buttons.find((button) => button.textContent?.includes('No expense'))?.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('1 of 1 expected expenses covered');
    expect(fixture.nativeElement.textContent).toContain('All covered');
    expect(fixture.nativeElement.textContent).toContain('Marked as no expense');
    const noExpenseRow = fixture.nativeElement.querySelector('li.grid');
    expect(noExpenseRow.querySelector('.bg-gray-100')).toBeTruthy();
    expect(noExpenseRow.textContent).not.toContain('Not entered yet');
    expect(noExpenseRow.classList.contains('bg-gray-50')).toBe(false);

    const undo = (Array.from(fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[])
      .find((button) => button.textContent?.includes('Undo'));
    undo?.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('0 of 1 expected expenses covered');
    expect(fixture.nativeElement.textContent).toContain('1 missing');
  });

  it('should prefill the expense modal from an expected slot', async () => {
    const expected: ExpectedExpensesResponse = {
      summary: { total: 1, covered: 0, missing: 1 },
      days: [{
        date: '2026-06-11',
        role: 'intermediate',
        slots: [{
          slotId: 'train-slot',
          category: ExpenseCategory.Train,
          detail: 'Paris → Lyon',
          state: 'missing',
          expenseId: null,
        }],
      }],
    };
    const store = TestBed.inject(MockStore);
    store.overrideSelector(selectExpectedExpenses, expected);
    store.overrideSelector(selectExpectedExpensesTripId, 'trip-1');
    store.overrideSelector(selectExpectedExpensesLoadStatus, 'success');
    store.refreshState();
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const enterAmount = (Array.from(fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[])
      .find((button) => button.textContent?.includes('Enter amount'));
    enterAmount?.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const form = fixture.debugElement.query(By.directive(ExpenseFormComponent)).componentInstance as ExpenseFormComponent;
    expect(form.defaultDate()).toBe('2026-06-11');
    expect(form.defaultCategory()).toBe(ExpenseCategory.Train);
    expect(form.defaultDescription()).toBe('Paris → Lyon');
    expect(form['form'].get('category')?.value).toBe(ExpenseCategory.Train);
    expect(form['form'].get('description')?.value).toBe('Paris → Lyon');
  });

  it('should pass the trip start date to the expense form as defaultDate', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    (fixture.componentInstance as any)['openExpenseForm']();
    fixture.detectChanges();
    await fixture.whenStable();

    const formDebugEl = fixture.debugElement.query(By.directive(ExpenseFormComponent));
    const expenseForm = formDebugEl.componentInstance as any;
    expect(expenseForm.defaultDate()).toBe('2026-06-10');
  });

  it('should navigate to the created expense after the expense form reports a save', async () => {
    const store = TestBed.inject(MockStore);
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    store.overrideSelector(selectExpensesLastCreatedExpenseId, 'expense-42');
    store.refreshState();

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    fixture.componentInstance['onExpenseSaved']();

    expect(navigateSpy).toHaveBeenCalledWith(['/expense', 'expense-42']);
  });

  it('should navigate to the created expense after saving an expected expense', async () => {
    const store = TestBed.inject(MockStore);
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    store.overrideSelector(selectExpensesLastCreatedExpenseId, 'expense-42');
    store.refreshState();

    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const component = fixture.componentInstance;
    component['enterExpectedExpense']({
      slotId: 'meal-slot',
      category: ExpenseCategory.Meal,
      detail: '',
      state: 'missing',
      expenseId: null,
    }, '2026-06-10');
    component['onExpenseSaved']();

    expect(navigateSpy).toHaveBeenCalledWith(['/expense', 'expense-42']);
    expect(component['isExpenseFormOpen']()).toBe(false);
  });

  it('should open the edit form modal when edit button is clicked', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();

    expect(component['isFormOpen']()).toBe(false);

    component['openEditForm']();
    fixture.detectChanges();

    expect(component['isFormOpen']()).toBe(true);

    const compiled = fixture.nativeElement as HTMLElement;
    const dialog = compiled.querySelector('dialog');
    expect(dialog).toBeTruthy();
  });

  it('should close the edit form modal when closeForm is called', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();

    component['openEditForm']();
    fixture.detectChanges();

    component['closeForm']();
    fixture.detectChanges();

    expect(component['isFormOpen']()).toBe(false);
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('dialog')).toBeNull();
  });
});

describe('TripDetailComponent — trip not found', () => {
  beforeEach(async () => {
    await setupModule([], 'non-existent-id');
  });

  it('should display not found message when trip is missing', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const text = compiled.textContent ?? '';
    expect(text).toContain('Trip not found.');
  });
});

describe('TripDetailComponent — delete operation', () => {
  let store: MockStore;

  beforeEach(async () => {
    store = await setupModule();
  });

  it('should show delete confirmation when delete button is clicked', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.componentInstance['showDeleteConfirm']()).toBe(false);

    fixture.componentInstance['requestDelete']();
    fixture.detectChanges();

    expect(fixture.componentInstance['showDeleteConfirm']()).toBe(true);

    const compiled = fixture.nativeElement as HTMLElement;
    const confirmDialog = compiled.querySelector('[role="alertdialog"]');
    expect(confirmDialog).toBeTruthy();
  });

  it('should hide confirmation when cancel is clicked', async () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();

    fixture.componentInstance['requestDelete']();
    fixture.detectChanges();

    fixture.componentInstance['cancelDelete']();
    fixture.detectChanges();

    expect(fixture.componentInstance['showDeleteConfirm']()).toBe(false);
  });

  it('should dispatch deleteTrip and navigate to calendar on success', () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();

    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    fixture.componentInstance['requestDelete']();
    fixture.componentInstance['onDelete']();

    store.overrideSelector(selectTripsDeleteStatus, 'success');
    store.refreshState();
    TestBed.flushEffects();

    expect(navigateSpy).toHaveBeenCalledWith(['/calendar']);
  });

  it('should show delete error message on failure', () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();

    fixture.componentInstance['requestDelete']();
    fixture.componentInstance['onDelete']();

    store.overrideSelector(selectTripsDeleteStatus, 'failure');
    store.refreshState();
    TestBed.flushEffects();

    expect(fixture.componentInstance['deleteError']()).toBe('tripDetail.deleteError');
  });
});

describe('TripDetailComponent — clear booking operation', () => {
  let store: MockStore;

  beforeEach(async () => {
    store = await setupModule([MOCK_TRIP_WITH_BOOKINGS]);
  });

  it('should dispatch updateTrip with hotel booking cleared', () => {
    const fixture = TestBed.createComponent(TripDetailComponent);
    fixture.detectChanges();

    const dispatchSpy = vi.spyOn(store, 'dispatch');

    fixture.componentInstance['requestClearBooking']('hotel');
    fixture.componentInstance['onClearBooking']();

    expect(dispatchSpy).toHaveBeenCalledWith(TripActions.updateTrip({
      id: MOCK_TRIP_WITH_BOOKINGS.id,
      request: {
        destination: MOCK_TRIP_WITH_BOOKINGS.destination,
        startDate: MOCK_TRIP_WITH_BOOKINGS.startDate,
        endDate: MOCK_TRIP_WITH_BOOKINGS.endDate,
        status: MOCK_TRIP_WITH_BOOKINGS.status,
        trainBooking: MOCK_TRIP_WITH_BOOKINGS.trainBooking ?? null,
        hotelBooking: null,
      },
    }));
  });
});
