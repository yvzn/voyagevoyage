import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { provideStore } from '@ngrx/store';
import { provideEffects } from '@ngrx/effects';

import { routes } from './app.routes';
import { tripsFeature } from './trip/store/trip.reducer';
import { settingsFeature } from './constraints/store/settings.reducer';
import { expensesFeature } from './expense/store/expense.reducer';
import { frequentExpenseFeature } from './frequent-expense/store/frequent-expense.reducer';
import { fiscalRuleFeature } from './fiscal-rule/store/fiscal-rule.reducer';
import { personalLeaveFeature } from './personal-leave/store/personal-leave.reducer';
import { noTravelDayFeature } from './no-travel-days/store/no-travel-day.reducer';
import { receiptsFeature } from './receipt/store/receipt.reducer';
import { bookingConfirmationsFeature } from './booking-confirmation/store/booking-confirmation.reducer';
import { dashboardFeature } from './dashboard/store/dashboard.reducer';
import * as dashboardEffects from './dashboard/store/dashboard.effects';
import * as tripEffects from './trip/store/trip.effects';
import * as settingsEffects from './constraints/store/settings.effects';
import * as expenseEffects from './expense/store/expense.effects';
import * as frequentExpenseEffects from './frequent-expense/store/frequent-expense.effects';
import * as fiscalRuleEffects from './fiscal-rule/store/fiscal-rule.effects';
import * as personalLeaveEffects from './personal-leave/store/personal-leave.effects';
import * as noTravelDayEffects from './no-travel-days/store/no-travel-day.effects';
import * as receiptEffects from './receipt/store/receipt.effects';
import * as bookingConfirmationEffects from './booking-confirmation/store/booking-confirmation.effects';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withXhr()),
    // provideTranslateHttpLoader must come after provideTranslateService so its
    // TranslateLoader registration overrides the default TranslateNoOpLoader.
    provideTranslateService({ lang: 'en' }),
    provideTranslateHttpLoader({ prefix: '/i18n/', suffix: '.json' }),
    provideStore({
      [dashboardFeature.name]: dashboardFeature.reducer,
      [tripsFeature.name]: tripsFeature.reducer,
      [settingsFeature.name]: settingsFeature.reducer,
      [expensesFeature.name]: expensesFeature.reducer,
      [frequentExpenseFeature.name]: frequentExpenseFeature.reducer,
      [fiscalRuleFeature.name]: fiscalRuleFeature.reducer,
      [personalLeaveFeature.name]: personalLeaveFeature.reducer,
      [noTravelDayFeature.name]: noTravelDayFeature.reducer,
      [receiptsFeature.name]: receiptsFeature.reducer,
      [bookingConfirmationsFeature.name]: bookingConfirmationsFeature.reducer,
    }),
    provideEffects(dashboardEffects, tripEffects, settingsEffects, expenseEffects, frequentExpenseEffects, fiscalRuleEffects, personalLeaveEffects, noTravelDayEffects, receiptEffects, bookingConfirmationEffects),
  ],
};
