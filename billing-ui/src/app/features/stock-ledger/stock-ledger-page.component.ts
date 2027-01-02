import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { Item } from '../../core/models/masters.models';
import { StockLedgerEntry } from '../../core/models/purchases.models';
import { MastersService } from '../../core/services/masters.service';
import { PurchasesService } from '../../core/services/purchases.service';
import { extractApiErrorMessage } from '../../core/utils/api-error.util';
import { PaginationBarComponent } from '../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-stock-ledger-page',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe, PaginationBarComponent],
  templateUrl: './stock-ledger-page.component.html',
})
export class StockLedgerPageComponent implements OnInit {
  private readonly purchasesService = inject(PurchasesService);
  private readonly mastersService = inject(MastersService);

  readonly entries = signal<StockLedgerEntry[]>([]);
  readonly items = signal<Item[]>([]);
  readonly totalCount = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;

  readonly selectedItemId = signal<number | null>(null);
  readonly selectedMovementType = signal('');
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
          this.purchasesService
            .getStockLedger({
              itemId: this.selectedItemId(),
              movementType: this.selectedMovementType() || undefined,
              fromDate: this.fromDate() || undefined,
              toDate: this.toDate() || undefined,
              page: this.page(),
              pageSize: this.pageSize,
            })
            .pipe(
              catchError((err: unknown) => {
                this.listError.set(extractApiErrorMessage(err, 'Failed to load stock ledger.'));
                return EMPTY;
              }),
              finalize(() => this.isLoading.set(false)),
            ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        this.entries.set(result.items);
        this.totalCount.set(result.totalCount);
      });
  }

  ngOnInit(): void {
    this.mastersService.getItems({ page: 1, pageSize: 100 }).subscribe({
      next: (res) => this.items.set(res.items),
      error: () => {
        // Non-blocking: ledger can still be viewed without item dropdown options
      },
    });
    this.reload$.next();
  }

  applyFilters(): void {
    this.page.set(1);
    this.reload$.next();
  }

  clearFilters(): void {
    this.selectedItemId.set(null);
    this.selectedMovementType.set('');
    this.fromDate.set('');
    this.toDate.set('');
    this.page.set(1);
    this.reload$.next();
  }

  onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.reload$.next();
  }
}
