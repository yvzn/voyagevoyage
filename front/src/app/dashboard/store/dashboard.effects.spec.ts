import { TestBed } from '@angular/core/testing';
import { provideMockActions } from '@ngrx/effects/testing';
import { Action } from '@ngrx/store';
import { Observable, Subject, of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AlertsService } from '../../alerts/alerts.service';
import { VoucherService } from '../../voucher/voucher.service';
import { DashboardState } from '../dashboard.model';
import { DashboardService } from '../dashboard.service';
import { DashboardActions } from './dashboard.actions';
import * as DashboardEffects from './dashboard.effects';

const STATE: DashboardState = {
  trips: { status: 'ok', data: [] },
  travelConstraints: { status: 'ok', data: null },
  publicHolidays: { status: 'ok', data: [] },
  schoolHolidays: { status: 'ok', data: [] },
  personalLeaves: { status: 'ok', data: [] },
  noTravelDays: { status: 'ok', data: [] },
  vouchers: { status: 'ok', data: [] },
  alerts: { status: 'error', data: null },
};

describe('Dashboard Effects', () => {
  let actions$: Subject<Action>;
  const dashboardService = { getState: vi.fn() };
  const voucherService = { applyDashboardSection: vi.fn() };
  const alertsService = { applyDashboardSection: vi.fn() };

  beforeEach(() => {
    actions$ = new Subject<Action>();
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [
        { provide: DashboardService, useValue: dashboardService },
        { provide: VoucherService, useValue: voucherService },
        { provide: AlertsService, useValue: alertsService },
        provideMockActions(() => actions$),
      ],
    });
  });

  it('should issue a single request and dispatch success', () => {
    dashboardService.getState.mockReturnValue(of(STATE));
    const effect$: Observable<Action> = TestBed.runInInjectionContext(() =>
      DashboardEffects.loadDashboardStateEffect(),
    );
    let result: Action | undefined;
    effect$.subscribe((action) => (result = action));

    actions$.next(DashboardActions.loadDashboardState());

    expect(dashboardService.getState).toHaveBeenCalledTimes(1);
    expect(result).toEqual(DashboardActions.loadDashboardStateSuccess({ state: STATE }));
  });

  it('should dispatch failure when the request fails', () => {
    dashboardService.getState.mockReturnValue(throwError(() => 'boom'));
    const effect$: Observable<Action> = TestBed.runInInjectionContext(() =>
      DashboardEffects.loadDashboardStateEffect(),
    );
    let result: Action | undefined;
    effect$.subscribe((action) => (result = action));

    actions$.next(DashboardActions.loadDashboardState());

    expect(result).toEqual(DashboardActions.loadDashboardStateFailure({ error: 'boom' }));
  });

  it('should hydrate vouchers and alerts from the success response', () => {
    const effect$ = TestBed.runInInjectionContext(() =>
      DashboardEffects.hydrateServicesFromDashboardEffect(),
    );
    effect$.subscribe();

    actions$.next(DashboardActions.loadDashboardStateSuccess({ state: STATE }));

    expect(voucherService.applyDashboardSection).toHaveBeenCalledWith(STATE.vouchers);
    expect(alertsService.applyDashboardSection).toHaveBeenCalledWith(STATE.alerts);
  });
});
