import { DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { Category } from '../../../core/models/masters.models';
import { StockReport } from '../../../core/models/reports.models';
import { MastersService } from '../../../core/services/masters.service';
import { ReportsService } from '../../../core/services/reports.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import {
  extractBlobApiErrorMessage,
  saveBlobResponse,
} from '../../../core/utils/file-download.util';
import { PaginationBarComponent } from '../../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-stock-report-page',
  standalone: true,
  imports: [FormsModule, DecimalPipe, PaginationBarComponent],
  templateUrl: './stock-report-page.component.html',
})
export class StockReportPageComponent implements OnInit {
  private readonly reportsService = inject(ReportsService);
  private readonly mastersService = inject(MastersService);

  readonly report = signal<StockReport | null>(null);
  readonly categories = signal<Category[]>([]);
  readonly categoryId = signal<number | null>(null);
  readonly search = signal('');
  readonly isActive = signal<boolean | null>(true);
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
            .getStockReport({
              categoryId: this.categoryId(),
              search: this.search(),
              isActive: this.isActive(),
              page: this.page(),
              pageSize: this.pageSize,
            })
            .pipe(
              catchError((err: unknown) => {
                this.error.set(extractApiErrorMessage(err, 'Failed to load stock report.'));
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
    this.mastersService.getCategories({ page: 1, pageSize: 100 }).subscribe({
      next: (res) => this.categories.set(res.items),
      error: () => {},
    });
    this.reload$.next();
  }

  applyFilters(): void {
    this.page.set(1);
    this.reload$.next();
  }

  resetFilters(): void {
    this.categoryId.set(null);
    this.search.set('');
    this.isActive.set(true);
    this.page.set(1);
    this.reload$.next();
  }

  onStatusChange(value: string): void {
    if (value === 'all') {
      this.isActive.set(null);
    } else {
      this.isActive.set(value === 'true');
    }
  }

  onPageChange(newPage: number): void {
    this.page.set(newPage);
    this.reload$.next();
  }

  exportExcel(): void {
    this.isExporting.set(true);
    this.error.set(null);

    this.reportsService
      .exportStockReport({
        categoryId: this.categoryId(),
        search: this.search(),
        isActive: this.isActive(),
      })
      .pipe(finalize(() => this.isExporting.set(false)))
      .subscribe({
        next: (response) => saveBlobResponse(response, 'stock-report.xlsx'),
        error: (err: unknown) => {
          void extractBlobApiErrorMessage(err, 'Failed to export stock report.').then((msg) => {
            this.error.set(msg);
          });
        },
      });
  }
}
