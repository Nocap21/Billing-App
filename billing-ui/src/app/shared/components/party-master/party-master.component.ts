import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { catchError, EMPTY, finalize, Subject, switchMap, tap } from 'rxjs';
import { Party } from '../../../core/models/masters.models';
import { AuthService } from '../../../core/services/auth.service';
import { MastersService } from '../../../core/services/masters.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import { ListFilterBarComponent } from '../list-filter-bar/list-filter-bar.component';
import { PaginationBarComponent } from '../pagination-bar/pagination-bar.component';

@Component({
  selector: 'app-party-master',
  standalone: true,
  imports: [ReactiveFormsModule, ListFilterBarComponent, PaginationBarComponent],
  templateUrl: './party-master.component.html',
})
export class PartyMasterComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly mastersService = inject(MastersService);
  readonly authService = inject(AuthService);

  readonly mode = input.required<'supplier' | 'customer'>();

  readonly title = computed(() => (this.mode() === 'supplier' ? 'Suppliers' : 'Customers'));
  readonly singular = computed(() => (this.mode() === 'supplier' ? 'Supplier' : 'Customer'));
  readonly canCreateOrEdit = computed(() =>
    this.mode() === 'customer' ? this.authService.isAuthenticated() : this.authService.isAdmin(),
  );
  readonly canToggleActive = computed(() => this.authService.isAdmin());

  readonly items = signal<Party[]>([]);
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
    name: ['', [Validators.required, Validators.maxLength(200)]],
    phone: ['', [Validators.maxLength(20)]],
    email: ['', [Validators.email, Validators.maxLength(256)]],
    stateCode: ['', [Validators.required, Validators.pattern(/^\d{2}$/)]],
    gstin: ['', [Validators.maxLength(15)]],
    address: ['', [Validators.maxLength(500)]],
  });

  private readonly loadTrigger$ = new Subject<void>();

  constructor() {
    this.loadTrigger$
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.listError.set(null);
        }),
        switchMap(() => {
          const query = {
            search: this.search(),
            page: this.page(),
            pageSize: this.pageSize,
            isActive: this.isActiveFilter(),
          };
          const request$ =
            this.mode() === 'supplier'
              ? this.mastersService.getSuppliers(query)
              : this.mastersService.getCustomers(query);

          return request$.pipe(
            catchError((err) => {
              this.isLoading.set(false);
              this.listError.set(
                extractApiErrorMessage(err, `Failed to load ${this.title().toLowerCase()}.`),
              );
              return EMPTY;
            }),
          );
        }),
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
    this.form.reset({
      name: '',
      phone: '',
      email: '',
      stateCode: '',
      gstin: '',
      address: '',
    });
    this.showForm.set(true);
  }

  openEdit(party: Party): void {
    this.editingId.set(party.id);
    this.formError.set(null);
    this.form.reset({
      name: party.name,
      phone: party.phone ?? '',
      email: party.email ?? '',
      stateCode: party.stateCode,
      gstin: party.gstin ?? '',
      address: party.address ?? '',
    });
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
    const payload = {
      name: raw.name,
      phone: raw.phone.trim() || null,
      email: raw.email.trim() || null,
      stateCode: raw.stateCode.trim(),
      gstin: raw.gstin.trim() || null,
      address: raw.address.trim() || null,
    };

    const id = this.editingId();
    const request$ =
      this.mode() === 'supplier'
        ? id
          ? this.mastersService.updateSupplier(id, payload)
          : this.mastersService.createSupplier(payload)
        : id
          ? this.mastersService.updateCustomer(id, payload)
          : this.mastersService.createCustomer(payload);

    request$.pipe(finalize(() => this.isSaving.set(false))).subscribe({
      next: () => {
        this.showForm.set(false);
        this.editingId.set(null);
        this.load();
      },
      error: (err) => {
        this.formError.set(
          extractApiErrorMessage(err, `Failed to save ${this.singular().toLowerCase()}.`),
        );
      },
    });
  }

  toggleActive(party: Party): void {
    if (
      party.isActive &&
      !window.confirm(`Deactivate ${this.singular().toLowerCase()} "${party.name}"?`)
    ) {
      return;
    }

    this.listError.set(null);
    const request$ =
      this.mode() === 'supplier'
        ? party.isActive
          ? this.mastersService.deactivateSupplier(party.id)
          : this.mastersService.activateSupplier(party.id)
        : party.isActive
          ? this.mastersService.deactivateCustomer(party.id)
          : this.mastersService.activateCustomer(party.id);

    request$.subscribe({
      next: () => this.load(),
      error: (err) => {
        this.listError.set(extractApiErrorMessage(err, 'Failed to update status.'));
      },
    });
  }
}
