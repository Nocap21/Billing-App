import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { catchError, EMPTY, finalize, forkJoin, Subject, switchMap, tap } from 'rxjs';
import { Category, Item, TaxRate } from '../../../core/models/masters.models';
import { AuthService } from '../../../core/services/auth.service';
import { MastersService } from '../../../core/services/masters.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import { ListFilterBarComponent } from '../../../shared/components/list-filter-bar/list-filter-bar.component';
import { PaginationBarComponent } from '../../../shared/components/pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-items-page',
  standalone: true,
  imports: [ReactiveFormsModule, DecimalPipe, ListFilterBarComponent, PaginationBarComponent],
  templateUrl: './items-page.component.html',
})
export class ItemsPageComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly mastersService = inject(MastersService);
  readonly authService = inject(AuthService);

  readonly items = signal<Item[]>([]);
  readonly categories = signal<Category[]>([]);
  readonly taxRates = signal<TaxRate[]>([]);
  readonly totalCount = signal(0);
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly search = signal('');
  readonly isActiveFilter = signal<boolean | null>(null);

  readonly isLoading = signal(false);
  readonly listError = signal<string | null>(null);

  readonly showForm = signal(false);
  readonly editingId = signal<number | null>(null);
  readonly editingItem = signal<Item | null>(null);
  readonly editingRowVersion = signal<string>('');
  readonly isSaving = signal(false);
  readonly formError = signal<string | null>(null);

  readonly categoryOptions = computed(() => {
    const active = this.categories().map((c) => ({
      id: c.id,
      label: c.name,
      isInactive: false,
    }));
    const item = this.editingItem();
    if (item && !active.some((c) => c.id === item.categoryId)) {
      return [
        { id: item.categoryId, label: `${item.categoryName} (inactive)`, isInactive: true },
        ...active,
      ];
    }
    return active;
  });

  readonly taxRateOptions = computed(() => {
    const active = this.taxRates().map((t) => ({
      id: t.id,
      label: `${t.name} (${t.ratePercent}%)`,
      isInactive: false,
    }));
    const item = this.editingItem();
    if (item && !active.some((t) => t.id === item.taxRateId)) {
      return [
        {
          id: item.taxRateId,
          label: `${item.taxRateName} (${item.taxRatePercent}%) (inactive)`,
          isInactive: true,
        },
        ...active,
      ];
    }
    return active;
  });

  private readonly activeCategoryValidator = (
    control: AbstractControl,
  ): ValidationErrors | null => {
    const id = Number(control.value);
    const option = this.categoryOptions().find((c) => c.id === id);
    return option?.isInactive ? { inactive: true } : null;
  };

  private readonly activeTaxRateValidator = (
    control: AbstractControl,
  ): ValidationErrors | null => {
    const id = Number(control.value);
    const option = this.taxRateOptions().find((t) => t.id === id);
    return option?.isInactive ? { inactive: true } : null;
  };

  readonly form = this.fb.nonNullable.group({
    code: ['', [Validators.required, Validators.maxLength(50)]],
    name: ['', [Validators.required, Validators.maxLength(200)]],
    hsnCode: ['', [Validators.maxLength(20)]],
    categoryId: [0, [Validators.required, Validators.min(1), this.activeCategoryValidator]],
    taxRateId: [0, [Validators.required, Validators.min(1), this.activeTaxRateValidator]],
    purchasePrice: [0, [Validators.required, Validators.min(0)]],
    salePrice: [0, [Validators.required, Validators.min(0)]],
    reorderLevel: [0, [Validators.required, Validators.min(0)]],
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
            .getItems({
              search: this.search(),
              page: this.page(),
              pageSize: this.pageSize,
              isActive: this.isActiveFilter(),
            })
            .pipe(
              catchError((err) => {
                this.isLoading.set(false);
                this.listError.set(extractApiErrorMessage(err, 'Failed to load items.'));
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
    this.loadLookups();
  }

  loadLookups(): void {
    forkJoin({
      categories: this.mastersService.getCategories({ page: 1, pageSize: 100, isActive: true }),
      taxRates: this.mastersService.getTaxRates({ page: 1, pageSize: 100, isActive: true }),
    }).subscribe({
      next: ({ categories, taxRates }) => {
        this.categories.set(categories.items);
        this.taxRates.set(taxRates.items);
        this.form.controls.categoryId.updateValueAndValidity();
        this.form.controls.taxRateId.updateValueAndValidity();
      },
    });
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
    this.loadLookups();
    this.editingId.set(null);
    this.editingItem.set(null);
    this.editingRowVersion.set('');
    this.formError.set(null);
    this.form.reset({
      code: '',
      name: '',
      hsnCode: '',
      categoryId: 0,
      taxRateId: 0,
      purchasePrice: 0,
      salePrice: 0,
      reorderLevel: 0,
    });
    this.showForm.set(true);
  }

  openEdit(item: Item): void {
    this.loadLookups();
    this.editingId.set(item.id);
    this.editingItem.set(item);
    this.editingRowVersion.set(item.rowVersion);
    this.formError.set(null);
    this.form.reset({
      code: item.code,
      name: item.name,
      hsnCode: item.hsnCode ?? '',
      categoryId: item.categoryId,
      taxRateId: item.taxRateId,
      purchasePrice: item.purchasePrice,
      salePrice: item.salePrice,
      reorderLevel: item.reorderLevel,
    });
    if (this.form.controls.categoryId.invalid) {
      this.form.controls.categoryId.markAsTouched();
    }
    if (this.form.controls.taxRateId.invalid) {
      this.form.controls.taxRateId.markAsTouched();
    }
    this.showForm.set(true);
  }

  cancelForm(): void {
    this.showForm.set(false);
    this.editingId.set(null);
    this.editingItem.set(null);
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
    const basePayload = {
      code: raw.code,
      name: raw.name,
      hsnCode: raw.hsnCode.trim() || null,
      categoryId: Number(raw.categoryId),
      taxRateId: Number(raw.taxRateId),
      purchasePrice: Number(raw.purchasePrice),
      salePrice: Number(raw.salePrice),
      reorderLevel: Number(raw.reorderLevel),
    };

    const id = this.editingId();
    const request$ = id
      ? this.mastersService.updateItem(id, {
          ...basePayload,
          rowVersion: this.editingRowVersion(),
        })
      : this.mastersService.createItem(basePayload);

    request$.pipe(finalize(() => this.isSaving.set(false))).subscribe({
      next: () => {
        this.showForm.set(false);
        this.editingId.set(null);
        this.load();
      },
      error: (err) => {
        this.formError.set(extractApiErrorMessage(err, 'Failed to save item.'));
      },
    });
  }

  toggleActive(item: Item): void {
    if (item.isActive && !window.confirm(`Deactivate item "${item.name}" (${item.code})?`)) {
      return;
    }

    this.listError.set(null);
    const request$ = item.isActive
      ? this.mastersService.deactivateItem(item.id, item.rowVersion)
      : this.mastersService.activateItem(item.id, item.rowVersion);

    request$.subscribe({
      next: () => this.load(),
      error: (err) => {
        this.listError.set(extractApiErrorMessage(err, 'Failed to update item status.'));
      },
    });
  }
}
