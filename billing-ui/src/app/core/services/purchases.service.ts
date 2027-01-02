import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../models/masters.models';
import {
  CancelPurchaseRequest,
  CreatePurchaseRequest,
  Purchase,
  PurchaseListQueryParams,
  StockLedgerEntry,
  StockLedgerListQueryParams,
  UpdatePurchaseRequest,
} from '../models/purchases.models';

@Injectable({
  providedIn: 'root',
})
export class PurchasesService {
  private readonly http = inject(HttpClient);

  getPurchases(query: PurchaseListQueryParams): Observable<PagedResult<Purchase>> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));

    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.status?.trim()) {
      params = params.set('status', query.status.trim());
    }
    if (query.fromDate) {
      params = params.set('fromDate', query.fromDate);
    }
    if (query.toDate) {
      params = params.set('toDate', query.toDate);
    }

    return this.http.get<PagedResult<Purchase>>('/api/purchases', { params });
  }

  getPurchase(id: number): Observable<Purchase> {
    return this.http.get<Purchase>(`/api/purchases/${id}`);
  }

  createPurchase(request: CreatePurchaseRequest): Observable<Purchase> {
    return this.http.post<Purchase>('/api/purchases', request);
  }

  updatePurchase(id: number, request: UpdatePurchaseRequest): Observable<Purchase> {
    return this.http.put<Purchase>(`/api/purchases/${id}`, request);
  }

  deleteDraft(id: number): Observable<void> {
    return this.http.delete<void>(`/api/purchases/${id}`);
  }

  postPurchase(id: number, rowVersion: string): Observable<Purchase> {
    return this.http.post<Purchase>(`/api/purchases/${id}/post`, { rowVersion });
  }

  cancelPurchase(id: number, request: CancelPurchaseRequest): Observable<Purchase> {
    return this.http.post<Purchase>(`/api/purchases/${id}/cancel`, request);
  }

  getStockLedger(query: StockLedgerListQueryParams): Observable<PagedResult<StockLedgerEntry>> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));

    if (query.itemId != null) {
      params = params.set('itemId', String(query.itemId));
    }
    if (query.movementType?.trim()) {
      params = params.set('movementType', query.movementType.trim());
    }
    if (query.fromDate) {
      params = params.set('fromDate', query.fromDate);
    }
    if (query.toDate) {
      params = params.set('toDate', query.toDate);
    }

    return this.http.get<PagedResult<StockLedgerEntry>>('/api/stock-ledger', { params });
  }
}
