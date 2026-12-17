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
    path: 'admin',
    component: AdminComponent,
    canActivate: [authGuard, roleGuard('Admin')],
  },
  { path: '**', redirectTo: 'home' },
];
