import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  BusinessProfile,
  Category,
  CreateItemRequest,
  CreateTaxRateRequest,
  Customer,
  Item,
  ListQueryParams,
  PagedResult,
  SaveCategoryRequest,
  SavePartyRequest,
  Supplier,
  TaxRate,
  UpdateBusinessProfileRequest,
  UpdateItemRequest,
  UpdateTaxRateRequest,
} from '../models/masters.models';

@Injectable({
  providedIn: 'root',
})
export class MastersService {
  private readonly http = inject(HttpClient);

  // Categories
  getCategories(query: ListQueryParams): Observable<PagedResult<Category>> {
    return this.http.get<PagedResult<Category>>('/api/categories', {
      params: this.buildListParams(query),
    });
  }

  createCategory(request: SaveCategoryRequest): Observable<Category> {
    return this.http.post<Category>('/api/categories', request);
  }

  updateCategory(id: number, request: SaveCategoryRequest): Observable<Category> {
    return this.http.put<Category>(`/api/categories/${id}`, request);
  }

  activateCategory(id: number): Observable<Category> {
    return this.http.post<Category>(`/api/categories/${id}/activate`, {});
  }

  deactivateCategory(id: number): Observable<Category> {
    return this.http.post<Category>(`/api/categories/${id}/deactivate`, {});
  }

  // Tax Rates
  getTaxRates(query: ListQueryParams): Observable<PagedResult<TaxRate>> {
    return this.http.get<PagedResult<TaxRate>>('/api/tax-rates', {
      params: this.buildListParams(query),
    });
  }

  createTaxRate(request: CreateTaxRateRequest): Observable<TaxRate> {
    return this.http.post<TaxRate>('/api/tax-rates', request);
  }

  updateTaxRate(id: number, request: UpdateTaxRateRequest): Observable<TaxRate> {
    return this.http.put<TaxRate>(`/api/tax-rates/${id}`, request);
  }

  activateTaxRate(id: number): Observable<TaxRate> {
    return this.http.post<TaxRate>(`/api/tax-rates/${id}/activate`, {});
  }

  deactivateTaxRate(id: number): Observable<TaxRate> {
    return this.http.post<TaxRate>(`/api/tax-rates/${id}/deactivate`, {});
  }

  // Items
  getItems(query: ListQueryParams): Observable<PagedResult<Item>> {
    return this.http.get<PagedResult<Item>>('/api/items', {
      params: this.buildListParams(query),
    });
  }

  createItem(request: CreateItemRequest): Observable<Item> {
    return this.http.post<Item>('/api/items', request);
  }

  updateItem(id: number, request: UpdateItemRequest): Observable<Item> {
    return this.http.put<Item>(`/api/items/${id}`, request);
  }

  activateItem(id: number, rowVersion: string): Observable<Item> {
    return this.http.post<Item>(`/api/items/${id}/activate`, { rowVersion });
  }

  deactivateItem(id: number, rowVersion: string): Observable<Item> {
    return this.http.post<Item>(`/api/items/${id}/deactivate`, { rowVersion });
  }

  // Suppliers
  getSuppliers(query: ListQueryParams): Observable<PagedResult<Supplier>> {
    return this.http.get<PagedResult<Supplier>>('/api/suppliers', {
      params: this.buildListParams(query),
    });
  }

  createSupplier(request: SavePartyRequest): Observable<Supplier> {
    return this.http.post<Supplier>('/api/suppliers', request);
  }

  updateSupplier(id: number, request: SavePartyRequest): Observable<Supplier> {
    return this.http.put<Supplier>(`/api/suppliers/${id}`, request);
  }

  activateSupplier(id: number): Observable<Supplier> {
    return this.http.post<Supplier>(`/api/suppliers/${id}/activate`, {});
  }

  deactivateSupplier(id: number): Observable<Supplier> {
    return this.http.post<Supplier>(`/api/suppliers/${id}/deactivate`, {});
  }

  // Customers
  getCustomers(query: ListQueryParams): Observable<PagedResult<Customer>> {
    return this.http.get<PagedResult<Customer>>('/api/customers', {
      params: this.buildListParams(query),
    });
  }

  createCustomer(request: SavePartyRequest): Observable<Customer> {
    return this.http.post<Customer>('/api/customers', request);
  }

  updateCustomer(id: number, request: SavePartyRequest): Observable<Customer> {
    return this.http.put<Customer>(`/api/customers/${id}`, request);
  }

  activateCustomer(id: number): Observable<Customer> {
    return this.http.post<Customer>(`/api/customers/${id}/activate`, {});
  }

  deactivateCustomer(id: number): Observable<Customer> {
    return this.http.post<Customer>(`/api/customers/${id}/deactivate`, {});
  }

  // Business Profile
  getBusinessProfile(): Observable<BusinessProfile> {
    return this.http.get<BusinessProfile>('/api/business-profile');
  }

  updateBusinessProfile(request: UpdateBusinessProfileRequest): Observable<BusinessProfile> {
    return this.http.put<BusinessProfile>('/api/business-profile', request);
  }

  private buildListParams(query: ListQueryParams): HttpParams {
    let params = new HttpParams()
      .set('page', query.page)
      .set('pageSize', query.pageSize);

    if (query.search && query.search.trim().length > 0) {
      params = params.set('search', query.search.trim());
    }

    if (query.isActive !== null && query.isActive !== undefined) {
      params = params.set('isActive', String(query.isActive));
    }

    return params;
  }
}
