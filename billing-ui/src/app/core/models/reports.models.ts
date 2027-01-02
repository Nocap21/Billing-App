import { PagedResult } from './masters.models';

export interface DailySalesPoint {
  date: string;
  grandTotal: number;
}

export interface SalesSummary {
  invoiceCount: number;
  subTotal: number;
  cgstTotal: number;
  sgstTotal: number;
  igstTotal: number;
  grandTotal: number;
  cancelledInvoiceCount: number;
  cancelledGrandTotal: number;
}

export interface SalesReportRow {
  id: number;
  invoiceNumber: string;
  invoiceDate: string;
  customerId: number;
  customerName: string;
  subTotal: number;
  cgstTotal: number;
  sgstTotal: number;
  igstTotal: number;
  grandTotal: number;
  paymentStatus: string;
}

export interface SalesReport {
  fromDate: string;
  toDate: string;
  summary: SalesSummary;
  dailyTotals: DailySalesPoint[];
  invoices: PagedResult<SalesReportRow>;
}

export interface StockReportRow {
  id: number;
  code: string;
  name: string;
  categoryId: number;
  categoryName: string;
  currentStock: number;
  purchasePrice: number;
  stockValue: number;
  isActive: boolean;
}

export interface StockReport {
  totalUnits: number;
  totalStockValue: number;
  items: PagedResult<StockReportRow>;
}

export interface LowStockReportRow {
  id: number;
  code: string;
  name: string;
  categoryName: string;
  currentStock: number;
  reorderLevel: number;
  shortfall: number;
  purchasePrice: number;
  estimatedRestockCost: number;
}

export interface CustomerOutstandingSubtotal {
  customerId: number;
  customerName: string;
  invoiceCount: number;
  totalDue: number;
}

export interface OutstandingInvoiceRow {
  id: number;
  invoiceNumber: string;
  invoiceDate: string;
  customerId: number;
  customerName: string;
  grandTotal: number;
  paidAmount: number;
  amountDue: number;
  ageDays: number;
  paymentStatus: string;
}

export interface OutstandingReport {
  invoiceDateUpTo: string;
  totalDue: number;
  customerSubtotals: CustomerOutstandingSubtotal[];
  invoices: PagedResult<OutstandingInvoiceRow>;
}

export interface InvoicePaymentMismatch {
  invoiceId: number;
  invoiceNumber: string | null;
  status: string;
  recordedPaidAmount: number;
  sumOfReceivedPayments: number;
  difference: number;
}

export interface ItemStockMismatch {
  itemId: number;
  code: string;
  name: string;
  currentStock: number;
  latestLedgerBalanceAfter: number;
}

export interface ReconciliationReport {
  fromDate: string;
  toDate: string;
  finalizedInvoiceCount: number;
  finalizedGrandTotal: number;
  paymentsReceivedTotal: number;
  paymentsReversedTotal: number;
  netPaymentsTotal: number;
  outstandingNowOnInvoicesUpToRangeEnd: number;
  paymentCheckPassed: boolean;
  paymentMismatches: InvoicePaymentMismatch[];
  stockCheckPassed: boolean;
  stockMismatches: ItemStockMismatch[];
}

export interface TopSellingItem {
  itemId: number;
  code: string;
  name: string;
  quantitySold: number;
  revenue: number;
}

export interface DashboardData {
  todaySalesTotal: number;
  todayInvoiceCount: number;
  thisMonthSalesTotal: number;
  totalOutstanding: number;
  lowStockCount: number;
  last30DaysSales: DailySalesPoint[];
  topItemsThisMonth: TopSellingItem[];
}
