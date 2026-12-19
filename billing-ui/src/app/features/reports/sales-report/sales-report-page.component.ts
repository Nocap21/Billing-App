import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { Customer } from '../../../core/models/masters.models';
import { SalesReport } from '../../../core/models/reports.models';
import { MastersService } from '../../../core/services/masters.service';
import { ReportsService } from '../../../core/services/reports.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import {
  extractBlobApiErrorMessage,
  saveBlobResponse,
} from '../../../core/utils/file-download.util';
import {
  getCurrentMonthStartIstDateString,
  getTodayIstDateString,
} from '../../../core/utils/ist-date.util';
import { PaginationBarComponent } from '../../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-sales-report-page',
  standalone: true,
  imports: [FormsModule, DatePipe, DecimalPipe, PaginationBarComponent],
  templateUrl: './sales-report-page.component.html',
})
export class SalesReportPageComponent implements OnInit {
  private readonly reportsService = inject(ReportsService);
  private readonly mastersService = inject(MastersService);

  readonly report = signal<SalesReport | null>(null);
  readonly customers = signal<Customer[]>([]);
  readonly fromDate = signal(getCurrentMonthStartIstDateString());
  readonly toDate = signal(getTodayIstDateString());
  readonly customerId = signal<number | null>(null);
  readonly page = signal(1);
  readonly pageSize = 15;

  readonly isLoading = signal(false);
  readonly isExporting = signal(false);
  readonly error = signal<string | null>(null);

  private readonly reload$ = new Subject<void>();

  constructor() {
    this.reload$
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.error.set(null);
        }),
        switchMap(() =>
          this.reportsService
            .getSalesReport({
              from: this.fromDate() || undefined,
              to: this.toDate() || undefined,
              customerId: this.customerId(),
              page: this.page(),
              pageSize: this.pageSize,
            })
            .pipe(
              catchError((err: unknown) => {
                this.error.set(extractApiErrorMessage(err, 'Failed to load sales report.'));
                return EMPTY;
              }),
              finalize(() => this.isLoading.set(false)),
            ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((data) => {
        this.report.set(data);
      });
  }

  ngOnInit(): void {
    this.mastersService.getCustomers({ page: 1, pageSize: 100 }).subscribe({
      next: (res) => this.customers.set(res.items),
      error: () => {},
    });
    this.reload$.next();
  }

  applyFilters(): void {
    this.page.set(1);
    this.reload$.next();
  }

  resetFilters(): void {
    this.fromDate.set(getCurrentMonthStartIstDateString());
    this.toDate.set(getTodayIstDateString());
    this.customerId.set(null);
    this.page.set(1);
    this.reload$.next();
  }

  onPageChange(newPage: number): void {
    this.page.set(newPage);
    this.reload$.next();
  }

  exportExcel(): void {
    this.isExporting.set(true);
    this.error.set(null);

    this.reportsService
      .exportSalesReport({
        from: this.fromDate() || undefined,
        to: this.toDate() || undefined,
        customerId: this.customerId(),
      })
      .pipe(finalize(() => this.isExporting.set(false)))
      .subscribe({
        next: (response) => saveBlobResponse(response, 'sales-report.xlsx'),
        error: (err: unknown) => {
          void extractBlobApiErrorMessage(err, 'Failed to export sales report.').then((msg) => {
            this.error.set(msg);
          });
        },
      });
  }
}
