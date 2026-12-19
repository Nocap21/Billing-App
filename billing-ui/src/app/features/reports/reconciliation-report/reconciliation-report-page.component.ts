import { DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { ReconciliationReport } from '../../../core/models/reports.models';
import { ReportsService } from '../../../core/services/reports.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import {
  getCurrentMonthStartIstDateString,
  getTodayIstDateString,
} from '../../../core/utils/ist-date.util';

@Component({
  selector: 'app-reconciliation-report-page',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './reconciliation-report-page.component.html',
})
export class ReconciliationReportPageComponent implements OnInit {
  private readonly reportsService = inject(ReportsService);

  readonly report = signal<ReconciliationReport | null>(null);
  readonly fromDate = signal(getCurrentMonthStartIstDateString());
  readonly toDate = signal(getTodayIstDateString());

  readonly isLoading = signal(false);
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
            .getReconciliationReport({
              from: this.fromDate() || undefined,
              to: this.toDate() || undefined,
            })
            .pipe(
              catchError((err: unknown) => {
                this.error.set(
                  extractApiErrorMessage(err, 'Failed to load reconciliation report.'),
                );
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

  applyFilters(): void {
    this.reload$.next();
  }

  resetFilters(): void {
    this.fromDate.set(getCurrentMonthStartIstDateString());
    this.toDate.set(getTodayIstDateString());
    this.reload$.next();
  }
}
