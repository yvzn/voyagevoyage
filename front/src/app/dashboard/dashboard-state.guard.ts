import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { Store } from '@ngrx/store';
import { DashboardActions } from './store/dashboard.actions';

/**
 * Loads the shared dashboard data once per visit of a route that renders dashboard widgets.
 * Existing store data stays visible meanwhile (stale-while-revalidate).
 */
export const dashboardStateGuard: CanActivateFn = () => {
  inject(Store).dispatch(DashboardActions.loadDashboardState());
  return true;
};
