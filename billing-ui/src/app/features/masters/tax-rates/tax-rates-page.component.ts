import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { TaxRate } from '../../../core/models/masters.models';
import { AuthService } from '../../../core/services/auth.service';
import { MastersService } from '../../../core/services/masters.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import { ListFilterBarComponent } from '../../../shared/components/list-filter-bar/list-filter-bar.component';
import { PaginationBarComponent } from '../../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-tax-rates-page',
  standalone: true,
  imports: [ReactiveFormsModule, ListFilterBarComponent, PaginationBarComponent],
  templateUrl: './tax-rates-page.component.html',
})
export class TaxRatesPageComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly mastersService = inject(MastersService);
  readonly authService = inject(AuthService);

  readonly items = signal<TaxRate[]>([]);
  readonly totalCount = signal(0);
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly search = signal('');
  readonly isActiveFilter = signal<boolean | null>(null);

  readonly isLoading = signal(false);
  readonly listError = signal<string | null>(null);

  readonly showForm = signal(false);
  readonly editingId = signal<number | null>(null);
  readonly isSaving = signal(false);
  readonly formError = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    ratePercent: [0, [Validators.required, Validators.min(0), Validators.max(100)]],
  });

  private readonly loadTrigger$ = new Subject<void>();

  constructor() {
    this.loadTrigger$
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.listError.set(null);
        }),
        switchMap(() =>
          this.mastersService
            .getTaxRates({
              search: this.search(),
              page: this.page(),
              pageSize: this.pageSize,
              isActive: this.isActiveFilter(),
            })
            .pipe(
              catchError((err) => {
                this.isLoading.set(false);
                this.listError.set(extractApiErrorMessage(err, 'Failed to load tax rates.'));
                return EMPTY;
              }),
            ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((res) => {
        this.isLoading.set(false);
        const lastPage = Math.max(1, Math.ceil(res.totalCount / this.pageSize));
        if (res.items.length === 0 && res.totalCount > 0 && this.page() > lastPage) {
          this.page.set(lastPage);
          this.load();
          return;
        }
        this.items.set(res.items);
        this.totalCount.set(res.totalCount);
      });
  }

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loadTrigger$.next();
  }

  onSearchChange(term: string): void {
    this.search.set(term);
    this.page.set(1);
    this.load();
  }

  onIsActiveChange(isActive: boolean | null): void {
    this.isActiveFilter.set(isActive);
    this.page.set(1);
    this.load();
  }

  onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.load();
  }

  openCreate(): void {
    this.editingId.set(null);
    this.formError.set(null);
    this.form.controls.ratePercent.enable();
    this.form.reset({ name: '', ratePercent: 0 });
    this.showForm.set(true);
  }

  openEdit(taxRate: TaxRate): void {
    this.editingId.set(taxRate.id);
    this.formError.set(null);
    this.form.reset({ name: taxRate.name, ratePercent: taxRate.ratePercent });
    this.form.controls.ratePercent.disable();
    this.showForm.set(true);
  }

  cancelForm(): void {
    this.showForm.set(false);
    this.editingId.set(null);
    this.formError.set(null);
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSaving.set(true);
    this.formError.set(null);

    const raw = this.form.getRawValue();
    const id = this.editingId();
    const request$ = id
      ? this.mastersService.updateTaxRate(id, { name: raw.name })
      : this.mastersService.createTaxRate({
          name: raw.name,
          ratePercent: Number(raw.ratePercent),
        });

    request$.pipe(finalize(() => this.isSaving.set(false))).subscribe({
      next: () => {
        this.showForm.set(false);
        this.editingId.set(null);
        this.load();
      },
      error: (err) => {
        this.formError.set(extractApiErrorMessage(err, 'Failed to save tax rate.'));
      },
    });
  }

  toggleActive(taxRate: TaxRate): void {
    if (taxRate.isActive && !window.confirm(`Deactivate tax rate "${taxRate.name}"?`)) {
      return;
    }

    this.listError.set(null);
    const request$ = taxRate.isActive
      ? this.mastersService.deactivateTaxRate(taxRate.id)
      : this.mastersService.activateTaxRate(taxRate.id);

    request$.subscribe({
      next: () => this.load(),
      error: (err) => {
        this.listError.set(extractApiErrorMessage(err, 'Failed to update tax rate status.'));
      },
    });
  }
}
