export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface ListQueryParams {
  search?: string;
  page: number;
  pageSize: number;
  isActive?: boolean | null;
}

export interface Category {
  id: number;
  name: string;
  description: string | null;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveCategoryRequest {
  name: string;
  description?: string | null;
}

export interface TaxRate {
  id: number;
  name: string;
  ratePercent: number;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface CreateTaxRateRequest {
  name: string;
  ratePercent: number;
}

export interface UpdateTaxRateRequest {
  name: string;
}

export interface Item {
  id: number;
  code: string;
  name: string;
  hsnCode: string | null;
  categoryId: number;
  categoryName: string;
  taxRateId: number;
  taxRateName: string;
  taxRatePercent: number;
  purchasePrice: number;
  salePrice: number;
  reorderLevel: number;
  currentStock: number;
  isActive: boolean;
  rowVersion: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface CreateItemRequest {
  code: string;
  name: string;
  hsnCode: string | null;
  categoryId: number;
  taxRateId: number;
  purchasePrice: number;
  salePrice: number;
  reorderLevel: number;
}

export interface UpdateItemRequest extends CreateItemRequest {
  rowVersion: string;
}

export interface Party {
  id: number;
  name: string;
  phone: string | null;
  email: string | null;
  address: string | null;
  gstin: string | null;
  stateCode: string;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export type Supplier = Party;
export type Customer = Party;

export interface SavePartyRequest {
  name: string;
  phone: string | null;
  email: string | null;
  address: string | null;
  gstin: string | null;
  stateCode: string;
}

export interface BusinessProfile {
  id: number;
  name: string;
  gstin: string | null;
  stateCode: string;
  address: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpdateBusinessProfileRequest {
  name: string;
  gstin: string | null;
  stateCode: string;
  address: string | null;
}
