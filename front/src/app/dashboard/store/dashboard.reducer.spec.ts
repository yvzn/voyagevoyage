import { Trip, TripStatus } from '../../trip/trip.model';
import { tripsFeature } from '../../trip/store/trip.reducer';
import { settingsFeature } from '../../constraints/store/settings.reducer';
import { personalLeaveFeature } from '../../personal-leave/store/personal-leave.reducer';
import { noTravelDayFeature } from '../../no-travel-days/store/no-travel-day.reducer';
import { DashboardState } from '../dashboard.model';
import { DashboardActions } from './dashboard.actions';
import { dashboardFeature } from './dashboard.reducer';

const TRIP: Trip = { id: '1', startDate: '2026-04-06', endDate: '2026-04-08', destination: 'Lyon', status: TripStatus.Confirmed };

function makeState(overrides: Partial<DashboardState> = {}): DashboardState {
  return {
    trips: { status: 'ok', data: [TRIP] },
    travelConstraints: { status: 'ok', data: null },
    publicHolidays: { status: 'ok', data: [] },
    schoolHolidays: { status: 'ok', data: [] },
    personalLeaves: { status: 'ok', data: [] },
    noTravelDays: { status: 'ok', data: [] },
    vouchers: { status: 'ok', data: [] },
    alerts: { status: 'ok', data: [] },
    ...overrides,
  };
}

describe('dashboard state reducers', () => {
  const init = { type: '@@init' } as never;

  it('should mark slices as loading on first load', () => {
    const action = DashboardActions.loadDashboardState();
    expect(tripsFeature.reducer(undefined, action).loadStatus).toBe('loading');
    expect(settingsFeature.reducer(undefined, action).loadStatus).toBe('loading');
    expect(settingsFeature.reducer(undefined, action).loadPublicHolidaysStatus).toBe('loading');
    expect(personalLeaveFeature.reducer(undefined, action).loadStatus).toBe('loading');
    expect(noTravelDayFeature.reducer(undefined, action).loadStatus).toBe('loading');
    expect(dashboardFeature.reducer(undefined, action).loadStatus).toBe('loading');
  });

  it('should keep cached data and success status during a background refresh', () => {
    const loaded = tripsFeature.reducer(
      tripsFeature.reducer(undefined, init),
      DashboardActions.loadDashboardStateSuccess({ state: makeState() }),
    );
    const refreshing = tripsFeature.reducer(loaded, DashboardActions.loadDashboardState());

    expect(refreshing.loadStatus).toBe('success');
    expect(refreshing.trips).toEqual([TRIP]);
  });

  it('should populate every slice on success', () => {
    const action = DashboardActions.loadDashboardStateSuccess({ state: makeState() });

    expect(tripsFeature.reducer(undefined, action)).toMatchObject({ trips: [TRIP], loadStatus: 'success' });
    expect(settingsFeature.reducer(undefined, action)).toMatchObject({
      loadStatus: 'success',
      loadPublicHolidaysStatus: 'success',
      loadSchoolHolidaysStatus: 'success',
    });
    expect(personalLeaveFeature.reducer(undefined, action).loadStatus).toBe('success');
    expect(noTravelDayFeature.reducer(undefined, action).loadStatus).toBe('success');
    expect(dashboardFeature.reducer(undefined, action).sectionStatus['trips']).toBe('ok');
  });

  it('should only fail the slices whose section failed', () => {
    const action = DashboardActions.loadDashboardStateSuccess({
      state: makeState({
        trips: { status: 'error', data: null },
        publicHolidays: { status: 'error', data: null },
      }),
    });

    expect(tripsFeature.reducer(undefined, action).loadStatus).toBe('failure');
    const settings = settingsFeature.reducer(undefined, action);
    expect(settings.loadStatus).toBe('success');
    expect(settings.loadPublicHolidaysStatus).toBe('failure');
    expect(settings.loadSchoolHolidaysStatus).toBe('success');
    expect(personalLeaveFeature.reducer(undefined, action).loadStatus).toBe('success');
    expect(dashboardFeature.reducer(undefined, action).sectionStatus['trips']).toBe('error');
  });

  it('should fail every slice when the request fails', () => {
    const action = DashboardActions.loadDashboardStateFailure({ error: 'boom' });

    expect(tripsFeature.reducer(undefined, action).loadStatus).toBe('failure');
    expect(settingsFeature.reducer(undefined, action).loadStatus).toBe('failure');
    expect(personalLeaveFeature.reducer(undefined, action).loadStatus).toBe('failure');
    expect(noTravelDayFeature.reducer(undefined, action).loadStatus).toBe('failure');
    expect(dashboardFeature.reducer(undefined, action)).toMatchObject({ loadStatus: 'failure', error: 'boom' });
  });
});
