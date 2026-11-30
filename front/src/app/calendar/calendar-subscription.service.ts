import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface CalendarSubscription {
  url: string;
}

@Injectable({
  providedIn: 'root',
})
export class CalendarSubscriptionService {
  private readonly http = inject(HttpClient);

  get(): Observable<CalendarSubscription> {
    return this.http.get<CalendarSubscription>('/api/calendar-subscriptions');
  }

  regenerate(): Observable<CalendarSubscription> {
    return this.http.post<CalendarSubscription>('/api/calendar-subscriptions/regenerate', {});
  }
}
