import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CalendarSubscriptionService } from './calendar-subscription.service';

describe('CalendarSubscriptionService', () => {
  let service: CalendarSubscriptionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CalendarSubscriptionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('gets the current subscription URL', () => {
    service.get().subscribe();

    const request = http.expectOne('/api/calendar-subscriptions');
    expect(request.request.method).toBe('GET');
    request.flush({ url: 'https://example/api/ics/token.ics' });
  });

  it('regenerates the subscription URL', () => {
    service.regenerate().subscribe();

    const request = http.expectOne('/api/calendar-subscriptions/regenerate');
    expect(request.request.method).toBe('POST');
    request.flush({ url: 'https://example/api/ics/new-token.ics' });
  });
});
