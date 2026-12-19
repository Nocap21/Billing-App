import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { AdminComponent } from './features/admin/admin.component';
import { HomeComponent } from './features/home/home.component';
import { LoginComponent } from './features/login/login.component';

export const routes: Routes = [
  { path: '', redirectTo: 'home', pathMatch: 'full' },
  { path: 'login', component: LoginComponent },
  { path: 'home', component: HomeComponent, canActivate: [authGuard] },
  {
    path: 'categories',
    loadComponent: () =>
      import('./features/masters/categories/categories-page.component').then(
        (m) => m.CategoriesPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'tax-rates',
    loadComponent: () =>
      import('./features/masters/tax-rates/tax-rates-page.component').then(
        (m) => m.TaxRatesPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'items',
    loadComponent: () =>
      import('./features/masters/items/items-page.component').then((m) => m.ItemsPageComponent),
    canActivate: [authGuard],
  },
  {
    path: 'suppliers',
    loadComponent: () =>
      import('./features/masters/suppliers/suppliers-page.component').then(
        (m) => m.SuppliersPageComponent,
      ),
    canActivate: [authGuard, roleGuard('Admin')],
  },
  {
    path: 'customers',
    loadComponent: () =>
      import('./features/masters/customers/customers-page.component').then(
        (m) => m.CustomersPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'business-profile',
    loadComponent: () =>
      import('./features/masters/business-profile/business-profile-page.component').then(
        (m) => m.BusinessProfilePageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'purchases',
    loadComponent: () =>
      import('./features/purchases/purchase-list/purchase-list-page.component').then(
        (m) => m.PurchaseListPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'purchases/new',
    loadComponent: () =>
      import('./features/purchases/purchase-form/purchase-form-page.component').then(
        (m) => m.PurchaseFormPageComponent,
      ),
    canActivate: [authGuard, roleGuard('Admin')],
  },
  {
    path: 'purchases/:id',
    loadComponent: () =>
      import('./features/purchases/purchase-form/purchase-form-page.component').then(
        (m) => m.PurchaseFormPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'invoices',
    loadComponent: () =>
      import('./features/invoices/invoice-list/invoice-list-page.component').then(
        (m) => m.InvoiceListPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'invoices/new',
    loadComponent: () =>
      import('./features/invoices/invoice-form/invoice-form-page.component').then(
        (m) => m.InvoiceFormPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'invoices/:id',
    loadComponent: () =>
      import('./features/invoices/invoice-form/invoice-form-page.component').then(
        (m) => m.InvoiceFormPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'stock-ledger',
    loadComponent: () =>
      import('./features/stock-ledger/stock-ledger-page.component').then(
        (m) => m.StockLedgerPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'reports/sales',
    loadComponent: () =>
      import('./features/reports/sales-report/sales-report-page.component').then(
        (m) => m.SalesReportPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'reports/stock',
    loadComponent: () =>
      import('./features/reports/stock-report/stock-report-page.component').then(
        (m) => m.StockReportPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'reports/low-stock',
    loadComponent: () =>
      import('./features/reports/low-stock-report/low-stock-report-page.component').then(
        (m) => m.LowStockReportPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'reports/outstanding',
    loadComponent: () =>
      import('./features/reports/outstanding-report/outstanding-report-page.component').then(
        (m) => m.OutstandingReportPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'reports/reconciliation',
    loadComponent: () =>
      import('./features/reports/reconciliation-report/reconciliation-report-page.component').then(
        (m) => m.ReconciliationReportPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'admin',
    component: AdminComponent,
    canActivate: [authGuard, roleGuard('Admin')],
  },
  { path: '**', redirectTo: 'home' },
];
