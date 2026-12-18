export type InvoiceStatus = 'Draft' | 'Finalized' | 'Cancelled';
export type InvoicePaymentStatus = 'Unpaid' | 'PartiallyPaid' | 'Paid';
export type PaymentMethod = 'Cash' | 'Upi' | 'Card' | 'BankTransfer';
export type PaymentRecordStatus = 'Received' | 'Reversed';

export interface InvoiceListItem {
  id: number;
  invoiceNumber: string | null;
  customerId: number;
  customerName: string;
  invoiceDate: string;
  placeOfSupplyStateCode: string;
  isInterState: boolean;
  status: InvoiceStatus;
  paymentStatus: InvoicePaymentStatus;
  subTotal: number;
  cgstTotal: number;
  sgstTotal: number;
  igstTotal: number;
  grandTotal: number;
  paidAmount: number;
  createdAtUtc: string;
  updatedAtUtc: string;
  rowVersion: string;
}

export interface InvoiceItem {
  id: number;
  itemId: number;
  itemCode: string;
  itemName: string;
  hsnCode: string | null;
  quantity: number;
  unitPrice: number;
  taxRatePercent: number;
  lineSubTotal: number;
  cgst: number;
  sgst: number;
  igst: number;
  lineTotal: number;
}

export interface Invoice extends InvoiceListItem {
  idempotencyKey: string;
  notes: string | null;
  finalizedAtUtc: string | null;
  cancelledAtUtc: string | null;
  cancelReason: string | null;
  items: InvoiceItem[];
}

export interface InvoiceListQueryParams {
  search?: string;
  status?: string;
  paymentStatus?: string;
  fromDate?: string;
  toDate?: string;
  page: number;
  pageSize: number;
}

export interface SaveInvoiceItemRequest {
  itemId: number;
  quantity: number;
  unitPrice?: number | null;
}

export interface CreateInvoiceRequest {
  customerId: number;
  invoiceDate: string;
  idempotencyKey: string;
  notes?: string | null;
  items: SaveInvoiceItemRequest[];
}

export interface UpdateInvoiceRequest {
  customerId: number;
  invoiceDate: string;
  notes?: string | null;
  rowVersion: string;
  items: SaveInvoiceItemRequest[];
}

export interface CancelInvoiceRequest {
  rowVersion: string;
  reason: string;
}

export interface Payment {
  id: number;
  invoiceId: number;
  amount: number;
  method: PaymentMethod;
  referenceNumber: string | null;
  paymentDate: string;
  status: PaymentRecordStatus;
  reversedAtUtc: string | null;
  reverseReason: string | null;
  createdByUserId: string;
  createdAtUtc: string;
  rowVersion: string;
}

export interface CreatePaymentRequest {
  amount: number;
  method: PaymentMethod;
  referenceNumber?: string | null;
  paymentDate: string;
  invoiceRowVersion?: string | null;
}

export interface ReversePaymentRequest {
  rowVersion: string;
  reason: string;
}
