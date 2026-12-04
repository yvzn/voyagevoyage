import { Component, computed, effect, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { NgClass } from '@angular/common';
import { Router } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { Store } from '@ngrx/store';
import {
  CalendarDay,
  CalendarWeek,
  getCalendarWeeks,
  getDayOfWeekNames,
  getMonthNames,
} from './calendar.utils';
import { LocaleService } from '../locale.service';
import { Trip, TripStatus } from '../trip/trip.model';
import { TripFormComponent } from '../trip/trip-form/trip-form';
import { TripActions } from '../trip/store/trip.actions';
import { SettingsActions } from '../constraints/store/settings.actions';
import { selectAllTrips, selectTripsLoadStatus, selectTripsError, selectCalendarMonth, selectCalendarYear } from '../trip/store/trip.selectors';
import { selectConstraints } from '../constraints/store/settings.selectors';
import { getTripStatusDotClass, getTripStatusTranslationKey } from '../trip/trip-status.utils';
import { CalendarGridComponent } from './calendar-grid';
import { CalendarAgendaComponent } from './calendar-agenda';
import { PersonalLeaveActions } from '../personal-leave/store/personal-leave.actions';
import { selectConstraintsPerDay } from './calendar.selectors';
import { NoTravelDayActions } from '../no-travel-days/store/no-travel-day.actions';
import { ExpenseActions } from '../expense/store/expense.actions';
import { selectAllExpenses } from '../expense/store/expense.selectors';
import { LoadingSpinnerComponent } from '../loading-spinner/loading-spinner';
import { CalendarSubscriptionService } from './calendar-subscription.service';

@Component({
  selector: 'app-calendar',
  standalone: true,
  imports: [NgClass, TranslatePipe, TripFormComponent, CalendarGridComponent, CalendarAgendaComponent, LoadingSpinnerComponent],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './calendar.html',
})
export class CalendarComponent {
  protected readonly localeService = inject(LocaleService);
  private readonly store = inject(Store);
  private readonly router = inject(Router);
  private readonly calendarSubscriptionService = inject(CalendarSubscriptionService);

  constructor() {
    this.store.dispatch(TripActions.loadTrips());
    this.store.dispatch(SettingsActions.loadSettings());
    this.store.dispatch(SettingsActions.loadPublicHolidays());
    this.store.dispatch(SettingsActions.loadSchoolHolidays());
    this.store.dispatch(PersonalLeaveActions.loadPersonalLeaves());
    this.store.dispatch(NoTravelDayActions.loadNoTravelDays());

    // Load expenses for all trips when trips are loaded
    effect(() => {
      const trips = this.trips();
      if (trips.length > 0) {
        this.store.dispatch(ExpenseActions.loadExpensesForTrips({ tripIds: trips.map(t => t.id) }));
      }
    });
  }

  protected readonly trips = this.store.selectSignal(selectAllTrips);
  protected readonly tripsLoadStatus = this.store.selectSignal(selectTripsLoadStatus);
  protected readonly tripsError = this.store.selectSignal(selectTripsError);
  protected readonly expenses = this.store.selectSignal(selectAllExpenses);

  protected readonly constraintsPerDay = this.store.selectSignal(selectConstraintsPerDay);
  protected readonly allowedDaysOfWeek = this.store.selectSignal(
    (state) => selectConstraints(state)?.allowedDaysOfWeek ?? [],
  );

  protected readonly currentYear = this.store.selectSignal(selectCalendarYear);
  protected readonly currentMonth = this.store.selectSignal(selectCalendarMonth);

  protected readonly monthNames = computed(() => getMonthNames(this.localeService.currentLocale()));
  protected readonly dayOfWeekNames = computed(() => getDayOfWeekNames(this.localeService.currentLocale()));
  protected readonly weeks = computed<CalendarWeek[]>(() =>
    getCalendarWeeks(this.currentYear(), this.currentMonth())
  );

  protected readonly displayMonth = computed(() => this.monthNames()[this.currentMonth()]);
  protected readonly displayYear = computed(() => this.currentYear().toString());

  protected readonly minYear = 2000;
  protected readonly maxYear = 2099;

  protected readonly TripStatus = TripStatus;

  protected readonly tripStatuses = [TripStatus.Planned, TripStatus.Confirmed, TripStatus.Cancelled];

  /** Whether the trip form modal is open */
  protected readonly isFormOpen = signal(false);

  /** The trip being edited, or null when creating a new trip */
  protected readonly editingTrip = signal<Trip | null>(null);

  /** Pre-filled date for new trip creation (YYYY-MM-DD) */
  protected readonly formDefaultDate = signal<string | null>(null);

  protected readonly viewMode = signal<'grid' | 'agenda'>(this.getDefaultViewMode());
  protected readonly isSubscriptionOpen = signal(false);
  protected readonly subscriptionUrl = signal<string | null>(null);
  protected readonly subscriptionStatus = signal<'idle' | 'loading' | 'success' | 'failure'>('idle');
  protected readonly subscriptionCopied = signal(false);
  protected readonly subscriptionCopyFailed = signal(false);

  protected readonly getTripStatusDotClass = getTripStatusDotClass;
  protected readonly getTripStatusTranslationKey = getTripStatusTranslationKey;

  private getDefaultViewMode(): 'grid' | 'agenda' {
    return typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia('(max-width: 767px)').matches
      ? 'agenda'
      : 'grid';
  }

  toggleViewMode(): void {
    this.viewMode.update(mode => mode === 'grid' ? 'agenda' : 'grid');
  }

  openSubscription(): void {
    this.isSubscriptionOpen.set(true);
    if (!this.subscriptionUrl() && this.subscriptionStatus() !== 'loading')
      this.loadSubscription();
  }

  closeSubscription(): void {
    this.isSubscriptionOpen.set(false);
  }

  loadSubscription(): void {
    this.subscriptionStatus.set('loading');
    this.subscriptionCopied.set(false);
    this.calendarSubscriptionService.get().subscribe({
      next: subscription => {
        this.subscriptionUrl.set(subscription.url);
        this.subscriptionStatus.set('success');
      },
      error: () => this.subscriptionStatus.set('failure'),
    });
  }

  regenerateSubscription(): void {
    this.subscriptionStatus.set('loading');
    this.subscriptionCopied.set(false);
    this.subscriptionCopyFailed.set(false);
    this.calendarSubscriptionService.regenerate().subscribe({
      next: subscription => {
        this.subscriptionUrl.set(subscription.url);
        this.subscriptionStatus.set('success');
      },
      error: () => this.subscriptionStatus.set('failure'),
    });
  }

  async copySubscriptionUrl(): Promise<void> {
    const url = this.subscriptionUrl();
    if (!url)
      return;

    try {
      await navigator.clipboard.writeText(url);
      this.subscriptionCopied.set(true);
      this.subscriptionCopyFailed.set(false);
    } catch {
      this.subscriptionCopied.set(false);
      this.subscriptionCopyFailed.set(true);
    }
  }

  private formatDayKey(day: CalendarDay): string {
    return `${day.year}-${String(day.month + 1).padStart(2, '0')}-${String(day.date).padStart(2, '0')}`;
  }

  openCreateForm(day?: CalendarDay): void {
    this.editingTrip.set(null);
    this.formDefaultDate.set(day ? this.formatDayKey(day) : null);
    this.isFormOpen.set(true);
  }

  navigateToTrip(trip: Trip): void {
    this.router.navigate(['/trip', trip.id]);
  }

  closeForm(): void {
    this.isFormOpen.set(false);
  }

  retryLoadTrips(): void {
    this.store.dispatch(TripActions.loadTrips());
  }

  goToPreviousMonth(): void {
    const month = this.currentMonth();
    const year = this.currentYear();
    if (month === 0) {
      this.store.dispatch(TripActions.setCalendarMonth({ month: 11, year: year - 1 }));
    } else {
      this.store.dispatch(TripActions.setCalendarMonth({ month: month - 1, year }));
    }
  }

  goToNextMonth(): void {
    const month = this.currentMonth();
    const year = this.currentYear();
    if (month === 11) {
      this.store.dispatch(TripActions.setCalendarMonth({ month: 0, year: year + 1 }));
    } else {
      this.store.dispatch(TripActions.setCalendarMonth({ month: month + 1, year }));
    }
  }

  goToToday(): void {
    const today = new Date();
    this.store.dispatch(TripActions.setCalendarMonth({ month: today.getMonth(), year: today.getFullYear() }));
  }

  onMonthChange(event: Event): void {
    const select = event.target as HTMLSelectElement;
    const month = Number(select.value);
    this.store.dispatch(TripActions.setCalendarMonth({ month, year: this.currentYear() }));
  }

  onYearChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    const value = Number(input.value);
    if (!isNaN(value) && value >= this.minYear && value <= this.maxYear) {
      this.store.dispatch(TripActions.setCalendarMonth({ month: this.currentMonth(), year: value }));
    }
  }
}
