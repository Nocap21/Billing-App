import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { InvoiceListItem } from '../../../core/models/invoices.models';
import { AuthService } from '../../../core/services/auth.service';
import { InvoicesService } from '../../../core/services/invoices.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import { PaginationBarComponent } from '../../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-invoice-list-page',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe, DecimalPipe, PaginationBarComponent],
  templateUrl: './invoice-list-page.component.html',
})
export class InvoiceListPageComponent implements OnInit {
  private readonly invoicesService = inject(InvoicesService);
  readonly authService = inject(AuthService);

  readonly invoices = signal<InvoiceListItem[]>([]);
  readonly totalCount = signal(0);
  readonly page = signal(1);
  readonly pageSize = 10;

  readonly search = signal('');
  readonly statusFilter = signal('');
  readonly paymentStatusFilter = signal('');
  readonly fromDate = signal('');
  readonly toDate = signal('');

  readonly isLoading = signal(false);
  readonly listError = signal<string | null>(null);

  private readonly reload$ = new Subject<void>();

  constructor() {
    this.reload$
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.listError.set(null);
        }),
        switchMap(() =>
          this.invoicesService
            .getInvoices({
              search: this.search() || undefined,
              status: this.statusFilter() || undefined,
              paymentStatus: this.paymentStatusFilter() || undefined,
              fromDate: this.fromDate() || undefined,
              toDate: this.toDate() || undefined,
              page: this.page(),
              pageSize: this.pageSize,
            })
            .pipe(
              catchError((err: unknown) => {
                this.listError.set(extractApiErrorMessage(err, 'Failed to load invoices.'));
                return EMPTY;
              }),
              finalize(() => this.isLoading.set(false)),
            ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        this.invoices.set(result.items);
        this.totalCount.set(result.totalCount);
      });
  }

  ngOnInit(): void {
    this.reload$.next();
  }

  applyFilters(): void {
    this.page.set(1);
    this.reload$.next();
  }

  clearFilters(): void {
    this.search.set('');
    this.statusFilter.set('');
    this.paymentStatusFilter.set('');
    this.fromDate.set('');
    this.toDate.set('');
    this.page.set(1);
    this.reload$.next();
  }

  onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.reload$.next();
  }

  statusBadgeClass(status: string): string {
    switch (status) {
      case 'Finalized':
        return 'badge bg-success';
      case 'Cancelled':
        return 'badge bg-danger';
      default:
        return 'badge bg-secondary';
    }
  }

  paymentStatusBadgeClass(paymentStatus: string): string {
    switch (paymentStatus) {
      case 'Paid':
        return 'badge bg-success';
      case 'PartiallyPaid':
        return 'badge bg-warning text-dark';
      default:
        return 'badge bg-secondary';
    }
  }
}
