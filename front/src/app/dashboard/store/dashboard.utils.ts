type LoadStatus = 'idle' | 'loading' | 'success' | 'failure';

/**
 * Stale-while-revalidate: a slice that already holds data keeps its `success` status
 * (and its data) during a background refresh instead of flashing a spinner.
 */
export function statusOnDashboardLoad(current: LoadStatus): LoadStatus {
  return current === 'success' ? 'success' : 'loading';
}
