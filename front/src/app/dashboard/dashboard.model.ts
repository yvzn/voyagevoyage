import { Alert } from '../alerts/alert.model';
import { TravelConstraints, PublicHoliday, SchoolHoliday } from '../constraints/constraints.model';
import { NoTravelDay } from '../no-travel-days/no-travel-day.model';
import { PersonalLeave } from '../personal-leave/personal-leave.model';
import { Trip } from '../trip/trip.model';
import { Voucher } from '../voucher/voucher.model';

export type DashboardSectionStatus = 'ok' | 'error';

/** One independently loaded section; `data` is only meaningful when `status` is `ok`. */
export interface DashboardSection<T> {
  status: DashboardSectionStatus;
  data: T | null;
}

export interface DashboardState {
  trips: DashboardSection<Trip[]>;
  travelConstraints: DashboardSection<TravelConstraints | null>;
  publicHolidays: DashboardSection<PublicHoliday[]>;
  schoolHolidays: DashboardSection<SchoolHoliday[]>;
  personalLeaves: DashboardSection<PersonalLeave[]>;
  noTravelDays: DashboardSection<NoTravelDay[]>;
  vouchers: DashboardSection<Voucher[]>;
  alerts: DashboardSection<Alert[]>;
}

export type DashboardSectionName = keyof DashboardState;
