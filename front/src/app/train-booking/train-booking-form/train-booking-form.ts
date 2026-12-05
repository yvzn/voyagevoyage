import {
  AfterViewInit,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  viewChild,
  ChangeDetectionStrategy
} from '@angular/core';
import { ReactiveFormsModule, FormBuilder } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { Store } from '@ngrx/store';
import { Trip, TrainBooking } from '../../trip/trip.model';
import { TripActions } from '../../trip/store/trip.actions';
import { selectTripsUpdateStatus } from '../../trip/store/trip.selectors';
import { isoToLocalDateTimeInput, localDateTimeToIso } from '../train-booking.utils';
import { LocaleService } from '../../locale.service';
import { LoadingSpinnerComponent } from '../../loading-spinner/loading-spinner';

@Component({
  selector: 'app-train-booking-form',
  standalone: true,
  imports: [ReactiveFormsModule, TranslatePipe, LoadingSpinnerComponent],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './train-booking-form.html',
})
export class TrainBookingFormComponent implements AfterViewInit {
  private readonly store = inject(Store);
  protected readonly localeService = inject(LocaleService);
  private readonly fb = inject(FormBuilder);

  readonly trip = input<Trip | null>(null);
  readonly saved = output<void>();
  readonly cancelled = output<void>();

  protected readonly dialogEl = viewChild.required<ElementRef<HTMLDialogElement>>('dialogEl');

  protected readonly form = this.fb.group({
    trainDeparture: [''],
    trainArrival: [''],
    trainDepartureDateTime: [''],
    trainReturnDateTime: [''],
  });

  private readonly updateStatus = this.store.selectSignal(selectTripsUpdateStatus);
  protected readonly isSaving = computed(() => this.updateStatus() === 'loading');
  protected readonly saveError = computed<string | null>(() =>
    this.updateStatus() === 'failure' ? 'trainBookingForm.saveError' : null,
  );

  private saveOp = false;

  constructor() {
    effect(() => {
      const t = this.trip();
      this.form.reset({
        trainDeparture: t?.trainBooking?.departure ?? '',
        trainArrival: t?.trainBooking?.arrival ?? '',
        trainDepartureDateTime: isoToLocalDateTimeInput(t?.trainBooking?.departureDateTime),
        trainReturnDateTime: isoToLocalDateTimeInput(t?.trainBooking?.returnDateTime),
      });
    });

    effect(() => {
      const us = this.updateStatus();
      if (this.saveOp) {
        if (us === 'success') { this.saveOp = false; this.saved.emit(); }
        else if (us === 'failure') { this.saveOp = false; }
      }
    });
  }

  ngAfterViewInit(): void {
    this.dialogEl().nativeElement.showModal();
  }

  protected onDialogCancel(event: Event): void {
    event.preventDefault();
    this.onCancel();
  }

  protected onBackdropClick(event: MouseEvent): void {
    if (event.target === this.dialogEl().nativeElement) {
      this.onCancel();
    }
  }

  protected onSubmit(): void {
    const trip = this.trip();
    if (!trip || this.isSaving()) return;

    const { trainDeparture, trainArrival, trainDepartureDateTime, trainReturnDateTime } = this.form.getRawValue();
    const trainBooking: TrainBooking | null =
      (trainDeparture?.trim() || trainArrival?.trim())
        ? {
            departure: trainDeparture?.trim() ?? '',
            arrival: trainArrival?.trim() ?? '',
            departureDateTime: localDateTimeToIso(trainDepartureDateTime),
            returnDateTime: localDateTimeToIso(trainReturnDateTime),
          }
        : null;

    this.saveOp = true;
    this.store.dispatch(TripActions.updateTrip({
      id: trip.id,
      request: {
        destination: trip.destination,
        startDate: trip.startDate,
        endDate: trip.endDate,
        status: trip.status,
        trainBooking,
        hotelBooking: trip.hotelBooking ?? null,
      },
    }));
  }

  protected onCancel(): void {
    this.cancelled.emit();
  }
}
