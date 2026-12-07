import { createFeature, createReducer, on } from '@ngrx/store';
import { Trip } from '../trip.model';
import { TripActions } from './trip.actions';
import { DashboardActions } from '../../dashboard/store/dashboard.actions';
import { statusOnDashboardLoad } from '../../dashboard/store/dashboard.utils';

export type ApiStatus = 'idle' | 'loading' | 'success' | 'failure';

export interface TripsState {
  trips: Trip[];
  loadStatus: ApiStatus;
  loadByIdStatus: ApiStatus;
  createStatus: ApiStatus;
  updateStatus: ApiStatus;
  deleteStatus: ApiStatus;
  error: string | null;
  selectedMonth: number;
  selectedYear: number;
}

const initialState: TripsState = {
  trips: [],
  loadStatus: 'idle',
  loadByIdStatus: 'idle',
  createStatus: 'idle',
  updateStatus: 'idle',
  deleteStatus: 'idle',
  error: null,
  selectedMonth: new Date().getMonth(),
  selectedYear: new Date().getFullYear(),
};

export const tripsFeature = createFeature({
  name: 'trips',
  reducer: createReducer(
    initialState,

    // Load
    on(TripActions.loadTrips, (state) => ({
      ...state,
      loadStatus: 'loading' as ApiStatus,
      error: null,
    })),
    on(TripActions.loadTripsSuccess, (state, { trips }) => ({
      ...state,
      trips,
      loadStatus: 'success' as ApiStatus,
    })),
    on(TripActions.loadTripsFailure, (state, { error }) => ({
      ...state,
      loadStatus: 'failure' as ApiStatus,
      error,
    })),

    // Dashboard state (stale-while-revalidate)
    on(DashboardActions.loadDashboardState, (state) => ({
      ...state,
      loadStatus: statusOnDashboardLoad(state.loadStatus) as ApiStatus,
    })),
    on(DashboardActions.loadDashboardStateSuccess, (state, { state: dashboard }) =>
      dashboard.trips.status === 'ok' && dashboard.trips.data
        ? { ...state, trips: dashboard.trips.data, loadStatus: 'success' as ApiStatus }
        : { ...state, loadStatus: 'failure' as ApiStatus, error: 'Failed to load trips' },
    ),
    on(DashboardActions.loadDashboardStateFailure, (state, { error }) => ({
      ...state,
      loadStatus: 'failure' as ApiStatus,
      error,
    })),

    // Load by id (trip detail page, direct navigation)
    on(TripActions.loadTripById, (state) => ({
      ...state,
      loadByIdStatus: 'loading' as ApiStatus,
      error: null,
    })),
    on(TripActions.loadTripByIdSuccess, (state, { trip }) => ({
      ...state,
      trips: state.trips.some((t) => t.id === trip.id)
        ? state.trips.map((t) => (t.id === trip.id ? trip : t))
        : [...state.trips, trip],
      loadByIdStatus: 'success' as ApiStatus,
    })),
    on(TripActions.loadTripByIdFailure, (state, { error }) => ({
      ...state,
      loadByIdStatus: 'failure' as ApiStatus,
      error,
    })),

    // Create
    on(TripActions.createTrip, (state) => ({
      ...state,
      createStatus: 'loading' as ApiStatus,
      error: null,
    })),
    on(TripActions.createTripSuccess, (state, { trip }) => ({
      ...state,
      trips: [...state.trips, trip],
      createStatus: 'success' as ApiStatus,
    })),
    on(TripActions.createTripFailure, (state, { error }) => ({
      ...state,
      createStatus: 'failure' as ApiStatus,
      error,
    })),

    // Update
    on(TripActions.updateTrip, (state) => ({
      ...state,
      updateStatus: 'loading' as ApiStatus,
      error: null,
    })),
    on(TripActions.updateTripSuccess, (state, { trip }) => ({
      ...state,
      trips: state.trips.map((t) => (t.id === trip.id ? trip : t)),
      updateStatus: 'success' as ApiStatus,
    })),
    on(TripActions.updateTripFailure, (state, { error }) => ({
      ...state,
      updateStatus: 'failure' as ApiStatus,
      error,
    })),

    // Delete
    on(TripActions.deleteTrip, (state) => ({
      ...state,
      deleteStatus: 'loading' as ApiStatus,
      error: null,
    })),
    on(TripActions.deleteTripSuccess, (state, { id }) => ({
      ...state,
      trips: state.trips.filter((t) => t.id !== id),
      deleteStatus: 'success' as ApiStatus,
    })),
    on(TripActions.deleteTripFailure, (state, { error }) => ({
      ...state,
      deleteStatus: 'failure' as ApiStatus,
      error,
    })),

    // Calendar navigation
    on(TripActions.setCalendarMonth, (state, { month, year }) => ({
      ...state,
      selectedMonth: month,
      selectedYear: year,
    })),
  ),
});

export const {
  name: tripsFeatureName,
  reducer: tripsReducer,
  selectTripsState,
  selectTrips,
  selectLoadStatus,
  selectLoadByIdStatus,
  selectCreateStatus,
  selectUpdateStatus,
  selectDeleteStatus,
  selectError,
  selectSelectedMonth,
  selectSelectedYear,
} = tripsFeature;
