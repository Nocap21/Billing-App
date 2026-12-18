import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, forkJoin } from 'rxjs';
import { Item, Supplier } from '../../../core/models/masters.models';
import { Purchase } from '../../../core/models/purchases.models';
import { AuthService } from '../../../core/services/auth.service';
import { MastersService } from '../../../core/services/masters.service';
import { PurchasesService } from '../../../core/services/purchases.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';

@Component({
  selector: 'app-purchase-form-page',
  standalone: true,
  imports: [ReactiveFormsModule, FormsModule, RouterLink, DatePipe, DecimalPipe],
  templateUrl: './purchase-form-page.component.html',
})
export class PurchaseFormPageComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly purchasesService = inject(PurchasesService);
  private readonly mastersService = inject(MastersService);
  readonly authService = inject(AuthService);

  readonly purchaseId = signal<number | null>(null);
  readonly purchase = signal<Purchase | null>(null);
  readonly suppliers = signal<Supplier[]>([]);
  readonly items = signal<Item[]>([]);

  readonly isLoading = signal(false);
  readonly isSubmitting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  // Confirmation modal state
  readonly activeDialog = signal<'post' | 'delete' | 'cancel' | null>(null);
  readonly cancelReason = signal('');

  readonly isNew = computed(() => this.purchaseId() === null);
  readonly isEditable = computed(() => {
    if (!this.authService.isAdmin()) {
      return false;
    }
    const current = this.purchase();
    return current === null || current.status === 'Draft';
  });

  readonly form = this.fb.group({
    supplierId: [null as number | null, [Validators.required, Validators.min(1)]],
    purchaseDate: [this.getTodayIstDateInput(), [Validators.required]],
    supplierInvoiceNumber: ['', [Validators.maxLength(100)]],
    notes: ['', [Validators.maxLength(1000)]],
    lines: this.fb.array([]),
  });

  get linesArray(): FormArray {
    return this.form.controls.lines as FormArray;
  }

  ngOnInit(): void {
    const idParam = this.route.snapshot.paramMap.get('id');
    if (idParam) {
      const id = Number(idParam);
      if (Number.isFinite(id) && id > 0) {
        this.purchaseId.set(id);
        this.loadExisting(id);
        return;
      }
    }

    // New purchase
    this.addLine();
    if (this.authService.isAdmin()) {
      this.loadMasterOptions();
    }
  }

  private loadMasterOptions(): void {
    forkJoin({
      suppliers: this.mastersService.getSuppliers({ page: 1, pageSize: 100, isActive: true }),
      items: this.mastersService.getItems({ page: 1, pageSize: 100, isActive: true }),
    }).subscribe({
      next: ({ suppliers, items }) => {
        this.suppliers.set(suppliers.items);
        this.items.set(items.items);
      },
      error: (err: unknown) => {
        this.errorMessage.set(extractApiErrorMessage(err, 'Failed to load suppliers or items.'));
      },
    });
  }

  private loadExisting(id: number): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    if (this.authService.isAdmin()) {
      forkJoin({
        purchase: this.purchasesService.getPurchase(id),
        suppliers: this.mastersService.getSuppliers({ page: 1, pageSize: 100, isActive: true }),
        items: this.mastersService.getItems({ page: 1, pageSize: 100, isActive: true }),
      })
        .pipe(finalize(() => this.isLoading.set(false)))
        .subscribe({
          next: ({ purchase, suppliers, items }) => {
            this.suppliers.set(suppliers.items);
            this.items.set(items.items);
            this.applyPurchase(purchase);
          },
          error: (err: unknown) => {
            this.errorMessage.set(extractApiErrorMessage(err, 'Failed to load purchase.'));
          },
        });
    } else {
      this.purchasesService
        .getPurchase(id)
        .pipe(finalize(() => this.isLoading.set(false)))
        .subscribe({
          next: (purchase) => this.applyPurchase(purchase),
          error: (err: unknown) => {
            this.errorMessage.set(extractApiErrorMessage(err, 'Failed to load purchase.'));
          },
        });
    }
  }

  private applyPurchase(purchase: Purchase): void {
    this.purchase.set(purchase);
    this.form.patchValue({
      supplierId: purchase.supplierId,
      purchaseDate: this.toIstDateInput(purchase.purchaseDate),
      supplierInvoiceNumber: purchase.supplierInvoiceNumber ?? '',
      notes: purchase.notes ?? '',
    });

    this.linesArray.clear();
    for (const line of purchase.items) {
      this.linesArray.push(
        this.fb.group({
          itemId: [line.itemId, [Validators.required, Validators.min(1)]],
          quantity: [line.quantity, [Validators.required, Validators.min(1)]],
          unitPrice: [line.unitPrice, [Validators.required, Validators.min(0)]],
          taxRatePercent: [line.taxRatePercent],
        }),
      );
    }

    if (this.linesArray.length === 0) {
      this.addLine();
    }

    this.form.markAsPristine();
  }

  addLine(): void {
    this.linesArray.push(
      this.fb.group({
        itemId: [null as number | null, [Validators.required, Validators.min(1)]],
        quantity: [1, [Validators.required, Validators.min(1)]],
        unitPrice: [0, [Validators.required, Validators.min(0)]],
        taxRatePercent: [0],
      }),
    );
    this.form.markAsDirty();
  }

  removeLine(index: number): void {
    if (this.linesArray.length <= 1) {
      return;
    }
    this.linesArray.removeAt(index);
    this.form.markAsDirty();
  }

  onItemSelected(index: number): void {
    const group = this.linesArray.at(index);
    const itemId = Number(group.get('itemId')?.value);
    const selected = this.items().find((i) => i.id === itemId);
    if (selected) {
      group.patchValue({
        unitPrice: selected.purchasePrice,
        taxRatePercent: selected.taxRatePercent,
      });
    }
  }

  getLinePreview(index: number): { subTotal: number; tax: number; total: number; taxPercent: number } {
    const group = this.linesArray.at(index);
    const qty = Number(group.get('quantity')?.value) || 0;
    const price = Number(group.get('unitPrice')?.value) || 0;
    const taxPercent = Number(group.get('taxRatePercent')?.value) || 0;

    const subTotal = this.roundMoney(qty * price);
    const tax = this.roundMoney(subTotal * (taxPercent / 100));
    const total = this.roundMoney(subTotal + tax);
    return { subTotal, tax, total, taxPercent };
  }

  getPreviewTotals(): { subTotal: number; taxTotal: number; grandTotal: number } {
    let subTotal = 0;
    let taxTotal = 0;
    for (let i = 0; i < this.linesArray.length; i++) {
      const line = this.getLinePreview(i);
      subTotal += line.subTotal;
      taxTotal += line.tax;
    }
    subTotal = this.roundMoney(subTotal);
    taxTotal = this.roundMoney(taxTotal);
    return {
      subTotal,
      taxTotal,
      grandTotal: this.roundMoney(subTotal + taxTotal),
    };
  }

  saveDraft(): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errorMessage.set('Please fill all required fields and valid line items.');
      return;
    }

    const raw = this.form.getRawValue();
    const lines = this.linesArray.controls.map((ctrl) => ({
      itemId: Number(ctrl.get('itemId')?.value),
      quantity: Number(ctrl.get('quantity')?.value),
      unitPrice: Number(ctrl.get('unitPrice')?.value),
    }));

    const purchaseDateIso = `${raw.purchaseDate}T00:00:00Z`;
    this.isSubmitting.set(true);

    const existing = this.purchase();
    if (!existing) {
      this.purchasesService
        .createPurchase({
          supplierId: Number(raw.supplierId),
          purchaseDate: purchaseDateIso,
          supplierInvoiceNumber: raw.supplierInvoiceNumber?.trim() || null,
          notes: raw.notes?.trim() || null,
          items: lines,
        })
        .pipe(finalize(() => this.isSubmitting.set(false)))
        .subscribe({
          next: (created) => {
            this.router.navigate(['/purchases', created.id]);
          },
          error: (err: unknown) => {
            this.errorMessage.set(extractApiErrorMessage(err, 'Failed to create purchase draft.'));
          },
        });
    } else {
      this.purchasesService
        .updatePurchase(existing.id, {
          supplierId: Number(raw.supplierId),
          purchaseDate: purchaseDateIso,
          supplierInvoiceNumber: raw.supplierInvoiceNumber?.trim() || null,
          notes: raw.notes?.trim() || null,
          rowVersion: existing.rowVersion,
          items: lines,
        })
        .pipe(finalize(() => this.isSubmitting.set(false)))
        .subscribe({
          next: (updated) => {
            this.applyPurchase(updated);
            this.successMessage.set('Draft saved.');
          },
          error: (err: unknown) => {
            this.errorMessage.set(extractApiErrorMessage(err, 'Failed to update purchase draft.'));
          },
        });
    }
  }

  openDialog(dialog: 'post' | 'delete' | 'cancel'): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    if (dialog === 'cancel') {
      this.cancelReason.set('');
    }
    this.activeDialog.set(dialog);
  }

  closeDialog(): void {
    this.activeDialog.set(null);
  }

  confirmPost(): void {
    const current = this.purchase();
    if (!current || this.isSubmitting() || this.form.dirty) {
      return;
    }

    this.isSubmitting.set(true);
    this.purchasesService
      .postPurchase(current.id, current.rowVersion)
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (posted) => {
          this.activeDialog.set(null);
          this.applyPurchase(posted);
          this.successMessage.set(`Purchase posted as ${posted.purchaseNumber}.`);
        },
        error: (err: unknown) => {
          this.activeDialog.set(null);
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to post purchase.'));
        },
      });
  }

  confirmDeleteDraft(): void {
    const current = this.purchase();
    if (!current) {
      return;
    }

    this.isSubmitting.set(true);
    this.purchasesService
      .deleteDraft(current.id)
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: () => {
          this.activeDialog.set(null);
          this.router.navigate(['/purchases']);
        },
        error: (err: unknown) => {
          this.activeDialog.set(null);
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to delete draft.'));
        },
      });
  }

  confirmCancel(): void {
    const current = this.purchase();
    const reason = this.cancelReason().trim();
    if (!current || !reason || this.isSubmitting() || this.form.dirty) {
      return;
    }

    this.isSubmitting.set(true);
    this.purchasesService
      .cancelPurchase(current.id, {
        rowVersion: current.rowVersion,
        reason,
      })
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (cancelled) => {
          this.activeDialog.set(null);
          this.applyPurchase(cancelled);
          this.successMessage.set('Purchase cancelled and stock reversed.');
        },
        error: (err: unknown) => {
          this.activeDialog.set(null);
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to cancel purchase.'));
        },
      });
  }

  statusBadgeClass(status: string): string {
    switch (status) {
      case 'Posted':
        return 'badge bg-success';
      case 'Cancelled':
        return 'badge bg-danger';
      default:
        return 'badge bg-secondary';
    }
  }

  private roundMoney(value: number): number {
    return Math.round((value + Number.EPSILON) * 100) / 100;
  }

  private getTodayIstDateInput(): string {
    return this.toIstDateInput(new Date().toISOString());
  }

  private toIstDateInput(isoDate: string): string {
    const date = new Date(isoDate);
    if (Number.isNaN(date.getTime())) {
      return '';
    }
    // Format as YYYY-MM-DD in Asia/Kolkata
    const parts = new Intl.DateTimeFormat('en-CA', {
      timeZone: 'Asia/Kolkata',
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).format(date);
    return parts;
  }
}
