import { createActionGroup, emptyProps, props } from '@ngrx/store';
import { DashboardState } from '../dashboard.model';

export const DashboardActions = createActionGroup({
  source: 'Dashboard',
  events: {
    'Load Dashboard State': emptyProps(),
    'Load Dashboard State Success': props<{ state: DashboardState }>(),
    'Load Dashboard State Failure': props<{ error: string }>(),
  },
});
