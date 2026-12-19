import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../models/masters.models';
import {
  DashboardData,
  LowStockReportRow,
  OutstandingReport,
  ReconciliationReport,
  SalesReport,
  StockReport,
} from '../models/reports.models';

@Injectable({
  providedIn: 'root',
})
export class ReportsService {
  private readonly http = inject(HttpClient);

  getSalesReport(query: {
    from?: string;
    to?: string;
    customerId?: number | null;
    page: number;
    pageSize: number;
  }): Observable<SalesReport> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));
    if (query.from) {
      params = params.set('from', query.from);
    }
    if (query.to) {
      params = params.set('to', query.to);
    }
    if (query.customerId != null) {
      params = params.set('customerId', String(query.customerId));
    }
    return this.http.get<SalesReport>('/api/reports/sales', { params });
  }

  getStockReport(query: {
    categoryId?: number | null;
    search?: string;
    isActive?: boolean | null;
    page: number;
    pageSize: number;
  }): Observable<StockReport> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));
    if (query.categoryId != null) {
      params = params.set('categoryId', String(query.categoryId));
    }
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.isActive !== null && query.isActive !== undefined) {
      params = params.set('isActive', String(query.isActive));
    }
    return this.http.get<StockReport>('/api/reports/stock', { params });
  }

  getLowStockReport(page: number, pageSize: number): Observable<PagedResult<LowStockReportRow>> {
    const params = new HttpParams()
      .set('page', String(page))
      .set('pageSize', String(pageSize));
    return this.http.get<PagedResult<LowStockReportRow>>('/api/reports/low-stock', { params });
  }

  getOutstandingReport(query: {
    customerId?: number | null;
    invoiceDateUpTo?: string;
    page: number;
    pageSize: number;
  }): Observable<OutstandingReport> {
    let params = new HttpParams()
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));
    if (query.customerId != null) {
      params = params.set('customerId', String(query.customerId));
    }
    if (query.invoiceDateUpTo) {
      params = params.set('invoiceDateUpTo', query.invoiceDateUpTo);
    }
    return this.http.get<OutstandingReport>('/api/reports/outstanding', { params });
  }

  getReconciliationReport(query: {
    from?: string;
    to?: string;
  }): Observable<ReconciliationReport> {
    let params = new HttpParams();
    if (query.from) {
      params = params.set('from', query.from);
    }
    if (query.to) {
      params = params.set('to', query.to);
    }
    return this.http.get<ReconciliationReport>('/api/reports/reconciliation', { params });
  }

  getDashboard(): Observable<DashboardData> {
    return this.http.get<DashboardData>('/api/reports/dashboard');
  }

  exportSalesReport(query: {
    from?: string;
    to?: string;
    customerId?: number | null;
  }): Observable<HttpResponse<Blob>> {
    let params = new HttpParams();
    if (query.from) {
      params = params.set('from', query.from);
    }
    if (query.to) {
      params = params.set('to', query.to);
    }
    if (query.customerId != null) {
      params = params.set('customerId', String(query.customerId));
    }
    return this.http.get('/api/reports/sales/export', {
      params,
      observe: 'response',
      responseType: 'blob',
    });
  }

  exportStockReport(query: {
    categoryId?: number | null;
    search?: string;
    isActive?: boolean | null;
  }): Observable<HttpResponse<Blob>> {
    let params = new HttpParams();
    if (query.categoryId != null) {
      params = params.set('categoryId', String(query.categoryId));
    }
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.isActive !== null && query.isActive !== undefined) {
      params = params.set('isActive', String(query.isActive));
    }
    return this.http.get('/api/reports/stock/export', {
      params,
      observe: 'response',
      responseType: 'blob',
    });
  }

  exportLowStockReport(): Observable<HttpResponse<Blob>> {
    return this.http.get('/api/reports/low-stock/export', {
      observe: 'response',
      responseType: 'blob',
    });
  }

  exportOutstandingReport(query: {
    customerId?: number | null;
    invoiceDateUpTo?: string;
  }): Observable<HttpResponse<Blob>> {
    let params = new HttpParams();
    if (query.customerId != null) {
      params = params.set('customerId', String(query.customerId));
    }
    if (query.invoiceDateUpTo) {
      params = params.set('invoiceDateUpTo', query.invoiceDateUpTo);
    }
    return this.http.get('/api/reports/outstanding/export', {
      params,
      observe: 'response',
      responseType: 'blob',
    });
  }
}
