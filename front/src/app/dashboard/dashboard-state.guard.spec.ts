import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';
import { MockStore, provideMockStore } from '@ngrx/store/testing';
import { vi } from 'vitest';
import { dashboardStateGuard } from './dashboard-state.guard';
import { DashboardActions } from './store/dashboard.actions';

describe('dashboardStateGuard', () => {
  it('should dispatch loadDashboardState on each activation and allow navigation', () => {
    TestBed.configureTestingModule({ providers: [provideMockStore()] });
    const store = TestBed.inject(MockStore);
    const dispatchSpy = vi.spyOn(store, 'dispatch');

    const run = () =>
      TestBed.runInInjectionContext(() =>
        dashboardStateGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
      );

    expect(run()).toBe(true);
    expect(run()).toBe(true);
    expect(dispatchSpy).toHaveBeenCalledTimes(2);
    expect(dispatchSpy).toHaveBeenCalledWith(DashboardActions.loadDashboardState());
  });
});
