import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Store } from '@ngrx/store';
import {
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  ChartConfiguration,
  DoughnutController,
  ArcElement,
  Legend,
  LineController,
  LineElement,
  LinearScale,
  PointElement,
  Tooltip,
} from 'chart.js';
import { ExpenseActions } from '../expense/store/expense.actions';
import { selectAllExpenses } from '../expense/store/expense.selectors';
import { formatCurrency } from '../expense/monthly-expense-summary.util';
import { LocaleService } from '../locale.service';
import { TripActions } from '../trip/store/trip.actions';
import { selectAllTrips } from '../trip/store/trip.selectors';
import { buildAnnualProjection, buildYearStatistics } from './statistics.util';

Chart.register(
  BarController,
  BarElement,
  CategoryScale,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  DoughnutController,
  ArcElement,
  Legend,
  Tooltip,
);

const PALETTE = ['#2563eb', '#16a34a', '#f59e0b', '#dc2626', '#7c3aed', '#0891b2', '#64748b'];

@Component({
  selector: 'app-statistics',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './statistics.html',
})
export class StatisticsComponent {
  private readonly store = inject(Store);
  private readonly translate = inject(TranslateService);
  private readonly localeService = inject(LocaleService);

  protected readonly minYear = 2000;
  protected readonly maxYear = 2099;
  protected readonly selectedYear = signal(new Date().getFullYear());
  private readonly darkMode = signal(false);
  private readonly trips = this.store.selectSignal(selectAllTrips);
  private readonly expenses = this.store.selectSignal(selectAllExpenses);

  protected readonly stats = computed(() =>
    buildYearStatistics(this.expenses(), this.trips(), this.selectedYear()),
  );
  protected readonly projection = computed(() =>
    buildAnnualProjection(this.stats().monthlyTotals, this.selectedYear()),
  );
  protected readonly hasData = computed(() => this.stats().total > 0);

  private readonly monthlyCanvas = viewChild<ElementRef<HTMLCanvasElement>>('monthlyCanvas');
  private readonly categoryCanvas = viewChild<ElementRef<HTMLCanvasElement>>('categoryCanvas');
  private readonly destinationCanvas = viewChild<ElementRef<HTMLCanvasElement>>('destinationCanvas');
  private readonly projectionCanvas = viewChild<ElementRef<HTMLCanvasElement>>('projectionCanvas');
  private charts: Chart[] = [];

  constructor() {
    this.store.dispatch(TripActions.loadTrips());

    // Tailwind's `dark:` variant follows the OS color scheme; charts must follow it too
    const darkQuery = window.matchMedia('(prefers-color-scheme: dark)');
    this.darkMode.set(darkQuery.matches);
    const onSchemeChange = (event: MediaQueryListEvent) => this.darkMode.set(event.matches);
    darkQuery.addEventListener('change', onSchemeChange);
    inject(DestroyRef).onDestroy(() => darkQuery.removeEventListener('change', onSchemeChange));

    effect(() => {
      const trips = this.trips();
      if (trips.length > 0) {
        this.store.dispatch(ExpenseActions.loadExpensesForTrips({ tripIds: trips.map((t) => t.id) }));
      }
    });

    effect(() => {
      const locale = this.localeService.currentLocale();
      const dark = this.darkMode();
      const stats = this.stats();
      const projection = this.projection();
      const canvases = [
        this.monthlyCanvas(),
        this.categoryCanvas(),
        this.destinationCanvas(),
        this.projectionCanvas(),
      ];
      this.destroyCharts();
      Chart.defaults.color = dark ? '#e5e7eb' : '#374151';
      Chart.defaults.borderColor = dark ? 'rgba(229, 231, 235, 0.2)' : 'rgba(0, 0, 0, 0.1)';
      if (!this.hasData() || canvases.some((c) => !c)) {
        return;
      }
      const t = (key: string) => this.translate.instant(key);
      const months = Array.from({ length: 12 }, (_, i) =>
        new Intl.DateTimeFormat(locale, { month: 'short' }).format(new Date(2024, i, 1)),
      );
      const currencyTick = (value: string | number) => formatCurrency(Number(value));

      const bar = (
        canvas: ElementRef<HTMLCanvasElement>,
        labels: string[],
        data: number[],
        label: string,
        horizontal = false,
      ): ChartConfiguration => ({
        type: 'bar',
        data: { labels, datasets: [{ label, data, backgroundColor: PALETTE[0] }] },
        options: {
          indexAxis: horizontal ? 'y' : 'x',
          responsive: true,
          maintainAspectRatio: false,
          scales: { [horizontal ? 'x' : 'y']: { beginAtZero: true, ticks: { callback: currencyTick } } },
        },
      });

      const [monthly, category, destination, projectionCanvas] = canvases as ElementRef<HTMLCanvasElement>[];
      this.charts = [
        new Chart(
          monthly.nativeElement,
          bar(monthly, months, stats.monthlyTotals, t('statistics.monthlyChartTitle')),
        ),
        new Chart(category.nativeElement, {
          type: 'doughnut',
          data: {
            labels: stats.categoryTotals.map((c) => t(`expenseCategory.${c.category}`)),
            datasets: [
              {
                data: stats.categoryTotals.map((c) => c.total),
                backgroundColor: stats.categoryTotals.map((_, i) => PALETTE[i % PALETTE.length]),
              },
            ],
          },
          options: { responsive: true, maintainAspectRatio: false },
        }),
        new Chart(
          destination.nativeElement,
          bar(
            destination,
            stats.destinationAverages.map((d) => d.destination),
            stats.destinationAverages.map((d) => d.average),
            t('statistics.destinationChartTitle'),
            true,
          ),
        ),
        new Chart(projectionCanvas.nativeElement, {
          type: 'line',
          data: {
            labels: months,
            datasets: [
              {
                label: t('statistics.actual'),
                data: projection.monthlyActual,
                borderColor: PALETTE[0],
                backgroundColor: PALETTE[0],
              },
              {
                label: t('statistics.projected'),
                data: projection.monthlyProjected,
                borderColor: PALETTE[2],
                backgroundColor: PALETTE[2],
                borderDash: [6, 4],
              },
            ],
          },
          options: {
            responsive: true,
            maintainAspectRatio: false,
            scales: { y: { beginAtZero: true, ticks: { callback: currencyTick } } },
          },
        }),
      ];
    });

    inject(DestroyRef).onDestroy(() => this.destroyCharts());
  }

  protected previousYear(): void {
    this.selectedYear.update((y) => y - 1);
  }

  protected nextYear(): void {
    this.selectedYear.update((y) => y + 1);
  }

  protected goToCurrentYear(): void {
    this.selectedYear.set(new Date().getFullYear());
  }

  protected onYearChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    const value = Number(input.value);
    if (Number.isInteger(value) && value >= this.minYear && value <= this.maxYear) {
      this.selectedYear.set(value);
    } else {
      input.value = String(this.selectedYear());
    }
  }

  protected formatCurrency(amount: number): string {
    return formatCurrency(amount);
  }

  private destroyCharts(): void {
    this.charts.forEach((chart) => chart.destroy());
    this.charts = [];
  }
}
