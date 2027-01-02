import { DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { PagedResult } from '../../../core/models/masters.models';
import { LowStockReportRow } from '../../../core/models/reports.models';
import { ReportsService } from '../../../core/services/reports.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import {
  extractBlobApiErrorMessage,
  saveBlobResponse,
} from '../../../core/utils/file-download.util';
import { PaginationBarComponent } from '../../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-low-stock-report-page',
  standalone: true,
  imports: [DecimalPipe, PaginationBarComponent],
  templateUrl: './low-stock-report-page.component.html',
})
export class LowStockReportPageComponent implements OnInit {
  private readonly reportsService = inject(ReportsService);

  readonly report = signal<PagedResult<LowStockReportRow> | null>(null);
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
          this.reportsService.getLowStockReport(this.page(), this.pageSize).pipe(
            catchError((err: unknown) => {
              this.error.set(extractApiErrorMessage(err, 'Failed to load low-stock report.'));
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
    this.reload$.next();
  }

  refresh(): void {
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
      .exportLowStockReport()
      .pipe(finalize(() => this.isExporting.set(false)))
      .subscribe({
        next: (response) => saveBlobResponse(response, 'low-stock-report.xlsx'),
        error: (err: unknown) => {
          void extractBlobApiErrorMessage(err, 'Failed to export low-stock report.').then((msg) => {
            this.error.set(msg);
          });
        },
      });
  }
}
