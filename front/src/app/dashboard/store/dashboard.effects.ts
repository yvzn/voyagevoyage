import { inject } from '@angular/core';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { catchError, map, of, switchMap, tap } from 'rxjs';
import { AlertsService } from '../../alerts/alerts.service';
import { VoucherService } from '../../voucher/voucher.service';
import { DashboardService } from '../dashboard.service';
import { DashboardActions } from './dashboard.actions';

export const loadDashboardStateEffect = createEffect(
  (actions$ = inject(Actions), dashboardService = inject(DashboardService)) =>
    actions$.pipe(
      ofType(DashboardActions.loadDashboardState),
      switchMap(() =>
        dashboardService.getState().pipe(
          map((state) => DashboardActions.loadDashboardStateSuccess({ state })),
          catchError((error: unknown) =>
            of(DashboardActions.loadDashboardStateFailure({ error: String(error) })),
          ),
        ),
      ),
    ),
  { functional: true },
);

/** Vouchers and alerts live in services (not NgRx slices): hydrate them from the same response. */
export const hydrateServicesFromDashboardEffect = createEffect(
  (
    actions$ = inject(Actions),
    voucherService = inject(VoucherService),
    alertsService = inject(AlertsService),
  ) =>
    actions$.pipe(
      ofType(DashboardActions.loadDashboardStateSuccess),
      tap(({ state }) => {
        voucherService.applyDashboardSection(state.vouchers);
        alertsService.applyDashboardSection(state.alerts);
      }),
    ),
  { functional: true, dispatch: false },
);
