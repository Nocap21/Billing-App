import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../models/masters.models';
import {
  CancelInvoiceRequest,
  CreateInvoiceRequest,
  CreatePaymentRequest,
  Invoice,
  InvoiceListItem,
  InvoiceListQueryParams,
  Payment,
  ReversePaymentRequest,
  UpdateInvoiceRequest,
} from '../models/invoices.models';

@Injectable({
  providedIn: 'root',
})
export class InvoicesService {
  private readonly http = inject(HttpClient);

  getInvoices(query: InvoiceListQueryParams): Observable<PagedResult<InvoiceListItem>> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));

    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.status?.trim()) {
      params = params.set('status', query.status.trim());
    }
    if (query.paymentStatus?.trim()) {
      params = params.set('paymentStatus', query.paymentStatus.trim());
    }
    if (query.fromDate) {
      params = params.set('fromDate', query.fromDate);
    }
    if (query.toDate) {
      params = params.set('toDate', query.toDate);
    }

    return this.http.get<PagedResult<InvoiceListItem>>('/api/invoices', { params });
  }

  getInvoice(id: number): Observable<Invoice> {
    return this.http.get<Invoice>(`/api/invoices/${id}`);
  }

  downloadPdf(id: number): Observable<HttpResponse<Blob>> {
    return this.http.get(`/api/invoices/${id}/pdf`, {
      observe: 'response',
      responseType: 'blob',
    });
  }

  createInvoice(request: CreateInvoiceRequest): Observable<Invoice> {
    return this.http.post<Invoice>('/api/invoices', request);
  }

  updateInvoice(id: number, request: UpdateInvoiceRequest): Observable<Invoice> {
    return this.http.put<Invoice>(`/api/invoices/${id}`, request);
  }

  deleteDraft(id: number): Observable<void> {
    return this.http.delete<void>(`/api/invoices/${id}`);
  }

  finalizeInvoice(id: number, rowVersion: string): Observable<Invoice> {
    return this.http.post<Invoice>(`/api/invoices/${id}/finalize`, { rowVersion });
  }

  cancelInvoice(id: number, request: CancelInvoiceRequest): Observable<Invoice> {
    return this.http.post<Invoice>(`/api/invoices/${id}/cancel`, request);
  }

  getPayments(invoiceId: number): Observable<Payment[]> {
    return this.http.get<Payment[]>(`/api/invoices/${invoiceId}/payments`);
  }

  addPayment(invoiceId: number, request: CreatePaymentRequest): Observable<Payment> {
    return this.http.post<Payment>(`/api/invoices/${invoiceId}/payments`, request);
  }

  reversePayment(
    invoiceId: number,
    paymentId: number,
    request: ReversePaymentRequest,
  ): Observable<Payment> {
    return this.http.post<Payment>(
      `/api/invoices/${invoiceId}/payments/${paymentId}/reverse`,
      request,
    );
  }
}
