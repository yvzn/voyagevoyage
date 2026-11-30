import { createFeature, createReducer, on } from '@ngrx/store';
import { DashboardSectionName, DashboardSectionStatus, DashboardState } from '../dashboard.model';
import { DashboardActions } from './dashboard.actions';
import { statusOnDashboardLoad } from './dashboard.utils';

export type DashboardApiStatus = 'idle' | 'loading' | 'success' | 'failure';

export interface DashboardFeatureState {
  /** `failure` means the request itself failed; per-section failures are in `sectionStatus`. */
  loadStatus: DashboardApiStatus;
  sectionStatus: Partial<Record<DashboardSectionName, DashboardSectionStatus>>;
  error: string | null;
}

const initialState: DashboardFeatureState = {
  loadStatus: 'idle',
  sectionStatus: {},
  error: null,
};

function extractSectionStatus(state: DashboardState): DashboardFeatureState['sectionStatus'] {
  return Object.fromEntries(
    (Object.keys(state) as DashboardSectionName[]).map((name) => [name, state[name].status]),
  );
}

export const dashboardFeature = createFeature({
  name: 'dashboard',
  reducer: createReducer(
    initialState,
    on(DashboardActions.loadDashboardState, (state) => ({
      ...state,
      loadStatus: statusOnDashboardLoad(state.loadStatus),
      error: null,
    })),
    on(DashboardActions.loadDashboardStateSuccess, (state, { state: dashboard }) => ({
      ...state,
      loadStatus: 'success' as DashboardApiStatus,
      sectionStatus: extractSectionStatus(dashboard),
    })),
    on(DashboardActions.loadDashboardStateFailure, (state, { error }) => ({
      ...state,
      loadStatus: 'failure' as DashboardApiStatus,
      error,
    })),
  ),
});

export const {
  name: dashboardFeatureName,
  reducer: dashboardReducer,
  selectDashboardState,
  selectLoadStatus: selectDashboardLoadStatus,
  selectSectionStatus: selectDashboardSectionStatus,
} = dashboardFeature;
