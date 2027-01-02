export type PurchaseStatus = 'Draft' | 'Posted' | 'Cancelled';

export interface PurchaseItem {
  id: number;
  itemId: number;
  itemCode: string;
  itemName: string;
  quantity: number;
  unitPrice: number;
  taxRatePercent: number;
  lineSubTotal: number;
  lineTax: number;
  lineTotal: number;
}

export interface Purchase {
  id: number;
  purchaseNumber: string | null;
  supplierId: number;
  supplierName: string;
  purchaseDate: string;
  supplierInvoiceNumber: string | null;
  status: PurchaseStatus;
  subTotal: number;
  taxTotal: number;
  grandTotal: number;
  notes: string | null;
  postedAtUtc: string | null;
  cancelledAtUtc: string | null;
  cancelReason: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  rowVersion: string;
  items: PurchaseItem[];
}

export interface PurchaseListQueryParams {
  search?: string;
  status?: string;
  fromDate?: string;
  toDate?: string;
  page: number;
  pageSize: number;
}

export interface SavePurchaseItemRequest {
  itemId: number;
  quantity: number;
  unitPrice: number;
}

export interface CreatePurchaseRequest {
  supplierId: number;
  purchaseDate: string;
  supplierInvoiceNumber?: string | null;
  notes?: string | null;
  items: SavePurchaseItemRequest[];
}

export interface UpdatePurchaseRequest {
  supplierId: number;
  purchaseDate: string;
  supplierInvoiceNumber?: string | null;
  notes?: string | null;
  rowVersion: string;
  items: SavePurchaseItemRequest[];
}

export interface CancelPurchaseRequest {
  rowVersion: string;
  reason: string;
}

export interface StockLedgerEntry {
  id: number;
  itemId: number;
  itemCode: string;
  itemName: string;
  movementType: 'PurchaseIn' | 'PurchaseCancelOut' | 'SaleOut' | 'SaleCancelIn' | string;
  quantityChange: number;
  balanceAfter: number;
  referenceType: string;
  referenceId: number;
  createdByUserId: string;
  createdAtUtc: string;
}

export interface StockLedgerListQueryParams {
  itemId?: number | null;
  movementType?: string | null;
  fromDate?: string;
  toDate?: string;
  page: number;
  pageSize: number;
}
