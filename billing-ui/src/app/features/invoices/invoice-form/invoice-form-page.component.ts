import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, finalize, forkJoin, of } from 'rxjs';
import { Invoice, Payment, PaymentMethod } from '../../../core/models/invoices.models';
import { BusinessProfile, Customer, Item } from '../../../core/models/masters.models';
import { AuthService } from '../../../core/services/auth.service';
import { InvoicesService } from '../../../core/services/invoices.service';
import { MastersService } from '../../../core/services/masters.service';
import { extractApiErrorMessage } from '../../../core/utils/api-error.util';
import {
  extractBlobApiErrorMessage,
  saveBlobResponse,
} from '../../../core/utils/file-download.util';

@Component({
  selector: 'app-invoice-form-page',
  standalone: true,
  imports: [ReactiveFormsModule, FormsModule, RouterLink, DatePipe, DecimalPipe],
  templateUrl: './invoice-form-page.component.html',
})
export class InvoiceFormPageComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly invoicesService = inject(InvoicesService);
  private readonly mastersService = inject(MastersService);
  readonly authService = inject(AuthService);

  readonly invoiceId = signal<number | null>(null);
  readonly invoice = signal<Invoice | null>(null);
  readonly payments = signal<Payment[]>([]);
  readonly customers = signal<Customer[]>([]);
  readonly items = signal<Item[]>([]);
  readonly businessProfile = signal<BusinessProfile | null>(null);
  readonly idempotencyKey = signal<string>(this.generateGuid());

  readonly isLoading = signal(false);
  readonly isSubmitting = signal(false);
  readonly isDownloadingPdf = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  // Dialog state
  readonly activeDialog = signal<'finalize' | 'delete' | 'cancel' | 'reversePayment' | null>(null);
  readonly cancelReason = signal('');
  readonly reverseTargetPayment = signal<Payment | null>(null);
  readonly reverseReason = signal('');

  // Add payment form state
  readonly paymentAmount = signal<number>(0);
  readonly paymentMethod = signal<PaymentMethod>('Cash');
  readonly paymentReference = signal('');
  readonly paymentDate = signal(this.getTodayIstDateInput());

  readonly isNew = computed(() => this.invoiceId() === null);
  readonly isEditable = computed(() => {
    const current = this.invoice();
    return current === null || current.status === 'Draft';
  });
  readonly amountDue = computed(() => {
    const current = this.invoice();
    if (!current) {
      return 0;
    }
    return this.roundMoney(Math.max(0, current.grandTotal - current.paidAmount));
  });
  readonly selectedCustomer = computed(() => {
    const customerId = Number(this.form.controls.customerId.value);
    return this.customers().find((c) => c.id === customerId) ?? null;
  });
  readonly previewIsInterState = computed(() => {
    const profileState = this.businessProfile()?.stateCode?.trim();
    const customerState = this.selectedCustomer()?.stateCode?.trim();
    if (!profileState || !customerState) {
      return false;
    }
    return profileState.toUpperCase() !== customerState.toUpperCase();
  });

  readonly form = this.fb.group({
    customerId: [null as number | null, [Validators.required, Validators.min(1)]],
    invoiceDate: [this.getTodayIstDateInput(), [Validators.required]],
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
        this.invoiceId.set(id);
        this.loadExisting(id);
        return;
      }
    }

    this.idempotencyKey.set(this.generateGuid());
    this.addLine();
    this.loadMasterOptions();
  }

  private loadMasterOptions(): void {
    forkJoin({
      customers: this.mastersService.getCustomers({ page: 1, pageSize: 100, isActive: true }),
      items: this.mastersService.getItems({ page: 1, pageSize: 100, isActive: true }),
      profile: this.mastersService.getBusinessProfile().pipe(catchError(() => of(null))),
    }).subscribe({
      next: ({ customers, items, profile }) => {
        this.customers.set(customers.items);
        this.items.set(items.items);
        this.businessProfile.set(profile);
      },
      error: (err: unknown) => {
        this.errorMessage.set(extractApiErrorMessage(err, 'Failed to load customers or items.'));
      },
    });
  }

  private loadExisting(id: number): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    forkJoin({
      invoice: this.invoicesService.getInvoice(id),
      payments: this.invoicesService.getPayments(id).pipe(catchError(() => of([] as Payment[]))),
      customers: this.mastersService.getCustomers({ page: 1, pageSize: 100, isActive: true }),
      items: this.mastersService.getItems({ page: 1, pageSize: 100, isActive: true }),
      profile: this.mastersService.getBusinessProfile().pipe(catchError(() => of(null))),
    })
      .pipe(finalize(() => this.isLoading.set(false)))
      .subscribe({
        next: ({ invoice, payments, customers, items, profile }) => {
          this.customers.set(customers.items);
          this.items.set(items.items);
          this.businessProfile.set(profile);
          this.payments.set(payments);
          this.applyInvoice(invoice);
        },
        error: (err: unknown) => {
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to load invoice.'));
        },
      });
  }

  private applyInvoice(invoice: Invoice): void {
    this.invoice.set(invoice);
    this.idempotencyKey.set(invoice.idempotencyKey);
    this.form.patchValue({
      customerId: invoice.customerId,
      invoiceDate: this.toIstDateInput(invoice.invoiceDate),
      notes: invoice.notes ?? '',
    });

    this.linesArray.clear();
    for (const line of invoice.items) {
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

    this.paymentAmount.set(this.roundMoney(Math.max(0, invoice.grandTotal - invoice.paidAmount)));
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
        unitPrice: selected.salePrice,
        taxRatePercent: selected.taxRatePercent,
      });
    }
  }

  getLinePreview(index: number): {
    subTotal: number;
    cgst: number;
    sgst: number;
    igst: number;
    total: number;
    taxPercent: number;
  } {
    const group = this.linesArray.at(index);
    const qty = Number(group.get('quantity')?.value) || 0;
    const price = Number(group.get('unitPrice')?.value) || 0;
    const taxPercent = Number(group.get('taxRatePercent')?.value) || 0;

    const subTotal = this.roundMoney(qty * price);
    const isInterState = this.previewIsInterState();
    const cgst = isInterState ? 0 : this.roundMoney((subTotal * taxPercent) / 200);
    const sgst = isInterState ? 0 : cgst;
    const igst = isInterState ? this.roundMoney((subTotal * taxPercent) / 100) : 0;
    const total = this.roundMoney(subTotal + cgst + sgst + igst);
    return { subTotal, cgst, sgst, igst, total, taxPercent };
  }

  getPreviewTotals(): {
    subTotal: number;
    cgstTotal: number;
    sgstTotal: number;
    igstTotal: number;
    grandTotal: number;
  } {
    let subTotal = 0;
    let cgstTotal = 0;
    let sgstTotal = 0;
    let igstTotal = 0;

    for (let i = 0; i < this.linesArray.length; i++) {
      const line = this.getLinePreview(i);
      subTotal += line.subTotal;
      cgstTotal += line.cgst;
      sgstTotal += line.sgst;
      igstTotal += line.igst;
    }

    subTotal = this.roundMoney(subTotal);
    cgstTotal = this.roundMoney(cgstTotal);
    sgstTotal = this.roundMoney(sgstTotal);
    igstTotal = this.roundMoney(igstTotal);

    return {
      subTotal,
      cgstTotal,
      sgstTotal,
      igstTotal,
      grandTotal: this.roundMoney(subTotal + cgstTotal + sgstTotal + igstTotal),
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

    const invoiceDateIso = `${raw.invoiceDate}T00:00:00Z`;
    this.isSubmitting.set(true);

    const existing = this.invoice();
    if (!existing) {
      this.invoicesService
        .createInvoice({
          customerId: Number(raw.customerId),
          invoiceDate: invoiceDateIso,
          idempotencyKey: this.idempotencyKey(),
          notes: raw.notes?.trim() || null,
          items: lines,
        })
        .pipe(finalize(() => this.isSubmitting.set(false)))
        .subscribe({
          next: (created) => {
            this.router.navigate(['/invoices', created.id]);
          },
          error: (err: unknown) => {
            this.errorMessage.set(extractApiErrorMessage(err, 'Failed to create invoice draft.'));
          },
        });
    } else {
      this.invoicesService
        .updateInvoice(existing.id, {
          customerId: Number(raw.customerId),
          invoiceDate: invoiceDateIso,
          notes: raw.notes?.trim() || null,
          rowVersion: existing.rowVersion,
          items: lines,
        })
        .pipe(finalize(() => this.isSubmitting.set(false)))
        .subscribe({
          next: (updated) => {
            this.applyInvoice(updated);
            this.successMessage.set('Draft saved.');
          },
          error: (err: unknown) => {
            this.errorMessage.set(extractApiErrorMessage(err, 'Failed to update invoice draft.'));
          },
        });
    }
  }

  openDialog(
    dialog: 'finalize' | 'delete' | 'cancel' | 'reversePayment',
    payment?: Payment,
  ): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    if (dialog === 'cancel') {
      this.cancelReason.set('');
    }
    if (dialog === 'reversePayment' && payment) {
      this.reverseTargetPayment.set(payment);
      this.reverseReason.set('');
    }
    this.activeDialog.set(dialog);
  }

  closeDialog(): void {
    this.activeDialog.set(null);
    this.reverseTargetPayment.set(null);
  }

  confirmFinalize(): void {
    const current = this.invoice();
    if (!current || this.isSubmitting() || this.form.dirty) {
      return;
    }

    this.isSubmitting.set(true);
    this.invoicesService
      .finalizeInvoice(current.id, current.rowVersion)
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (finalized) => {
          this.activeDialog.set(null);
          this.applyInvoice(finalized);
          this.refreshPayments(finalized.id);
          this.successMessage.set(`Invoice finalized as ${finalized.invoiceNumber}.`);
        },
        error: (err: unknown) => {
          this.activeDialog.set(null);
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to finalize invoice.'));
        },
      });
  }

  confirmDeleteDraft(): void {
    const current = this.invoice();
    if (!current) {
      return;
    }

    this.isSubmitting.set(true);
    this.invoicesService
      .deleteDraft(current.id)
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: () => {
          this.activeDialog.set(null);
          this.router.navigate(['/invoices']);
        },
        error: (err: unknown) => {
          this.activeDialog.set(null);
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to delete draft.'));
        },
      });
  }

  confirmCancel(): void {
    const current = this.invoice();
    const reason = this.cancelReason().trim();
    if (!current || !reason || this.isSubmitting() || this.form.dirty) {
      return;
    }

    this.isSubmitting.set(true);
    this.invoicesService
      .cancelInvoice(current.id, {
        rowVersion: current.rowVersion,
        reason,
      })
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (cancelled) => {
          this.activeDialog.set(null);
          this.applyInvoice(cancelled);
          this.successMessage.set('Invoice cancelled and stock restored.');
        },
        error: (err: unknown) => {
          this.activeDialog.set(null);
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to cancel invoice.'));
        },
      });
  }

  submitPayment(): void {
    const current = this.invoice();
    if (!current || current.status !== 'Finalized' || this.isSubmitting()) {
      return;
    }

    const amount = Number(this.paymentAmount());
    if (!Number.isFinite(amount) || amount <= 0) {
      this.errorMessage.set('Payment amount must be greater than zero.');
      return;
    }

    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.isSubmitting.set(true);

    this.invoicesService
      .addPayment(current.id, {
        amount,
        method: this.paymentMethod(),
        referenceNumber: this.paymentReference().trim() || null,
        paymentDate: `${this.paymentDate()}T00:00:00Z`,
        invoiceRowVersion: current.rowVersion,
      })
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: () => {
          this.paymentReference.set('');
          this.reloadInvoiceAndPayments(current.id, 'Payment recorded.');
        },
        error: (err: unknown) => {
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to record payment.'));
        },
      });
  }

  confirmReversePayment(): void {
    const current = this.invoice();
    const target = this.reverseTargetPayment();
    const reason = this.reverseReason().trim();
    if (!current || !target || !reason || this.isSubmitting()) {
      return;
    }

    this.isSubmitting.set(true);
    this.invoicesService
      .reversePayment(current.id, target.id, {
        rowVersion: target.rowVersion,
        reason,
      })
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: () => {
          this.closeDialog();
          this.reloadInvoiceAndPayments(current.id, 'Payment reversed.');
        },
        error: (err: unknown) => {
          this.closeDialog();
          this.errorMessage.set(extractApiErrorMessage(err, 'Failed to reverse payment.'));
        },
      });
  }

  printInvoice(): void {
    window.print();
  }

  downloadPdf(): void {
    const current = this.invoice();
    if (!current || (current.status !== 'Finalized' && current.status !== 'Cancelled')) {
      return;
    }

    this.isDownloadingPdf.set(true);
    this.errorMessage.set(null);

    this.invoicesService
      .downloadPdf(current.id)
      .pipe(finalize(() => this.isDownloadingPdf.set(false)))
      .subscribe({
        next: (response) => {
          const fallback = `${current.invoiceNumber || `invoice-${current.id}`}.pdf`;
          saveBlobResponse(response, fallback);
        },
        error: (err: unknown) => {
          void extractBlobApiErrorMessage(err, 'Failed to download invoice PDF.').then((msg) => {
            this.errorMessage.set(msg);
          });
        },
      });
  }

  private reloadInvoiceAndPayments(id: number, message: string): void {
    forkJoin({
      invoice: this.invoicesService.getInvoice(id),
      payments: this.invoicesService.getPayments(id),
    }).subscribe({
      next: ({ invoice, payments }) => {
        this.payments.set(payments);
        this.applyInvoice(invoice);
        this.successMessage.set(message);
      },
      error: (err: unknown) => {
        this.errorMessage.set(extractApiErrorMessage(err, 'Failed to refresh invoice.'));
      },
    });
  }

  private refreshPayments(id: number): void {
    this.invoicesService.getPayments(id).subscribe({
      next: (payments) => this.payments.set(payments),
    });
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

  private generateGuid(): string {
    return typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(16).slice(2)}`;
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
    return new Intl.DateTimeFormat('en-CA', {
      timeZone: 'Asia/Kolkata',
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).format(date);
  }
}
