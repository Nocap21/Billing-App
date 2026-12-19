import { DecimalPipe } from '@angular/common';
import {
  Component,
  ElementRef,
  inject,
  OnDestroy,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  LinearScale,
  Tooltip,
} from 'chart.js';
import { DashboardData } from '../../core/models/reports.models';
import { AuthService } from '../../core/services/auth.service';
import { ReportsService } from '../../core/services/reports.service';
import { extractApiErrorMessage } from '../../core/utils/api-error.util';

Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip);

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink, DecimalPipe],
  templateUrl: './home.component.html',
})
export class HomeComponent implements OnInit, OnDestroy {
  readonly authService = inject(AuthService);
  private readonly reportsService = inject(ReportsService);

  readonly chartCanvas = viewChild<ElementRef<HTMLCanvasElement>>('salesChart');

  readonly dashboard = signal<DashboardData | null>(null);
  readonly isLoading = signal(false);
  readonly error = signal<string | null>(null);

  private chart: Chart | null = null;

  ngOnInit(): void {
    this.loadDashboard();
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
    this.chart = null;
  }

  loadDashboard(): void {
    this.isLoading.set(true);
    this.error.set(null);

    this.reportsService.getDashboard().subscribe({
      next: (data) => {
        this.dashboard.set(data);
        this.isLoading.set(false);
        queueMicrotask(() => this.renderChart(data));
      },
      error: (err: unknown) => {
        this.error.set(extractApiErrorMessage(err, 'Failed to load dashboard.'));
        this.isLoading.set(false);
      },
    });
  }

  private renderChart(data: DashboardData): void {
    const canvas = this.chartCanvas()?.nativeElement;
    if (!canvas) {
      return;
    }

    this.chart?.destroy();
    this.chart = new Chart(canvas, {
      type: 'bar',
      data: {
        labels: data.last30DaysSales.map((d) => d.date.slice(5)),
        datasets: [
          {
            label: 'Daily Sales',
            data: data.last30DaysSales.map((d) => d.grandTotal),
            backgroundColor: '#0d6efd',
          },
        ],
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: false },
        },
        scales: {
          y: { beginAtZero: true },
        },
      },
    });
  }
}
