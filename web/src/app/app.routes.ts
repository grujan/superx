import { Routes } from '@angular/router';
import { customerGuard, permissionGuard } from '@/core/auth';

// Every page is lazy-loaded: its code is only downloaded when you first open it. The guards only
// keep the menu honest; the API refuses anything the user may not do either way.
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'shop' },
  {
    path: 'sign-in',
    title: 'Sign in · SuperX',
    loadComponent: () => import('@/auth/sign-in-page').then((m) => m.SignInPage),
  },
  {
    path: 'shop',
    title: 'Catalog · SuperX',
    loadComponent: () => import('@/shop/catalog-page').then((m) => m.CatalogPage),
  },
  {
    path: 'cart',
    title: 'Cart · SuperX',
    canActivate: [customerGuard],
    loadComponent: () => import('@/shop/cart-page').then((m) => m.CartPage),
  },
  {
    path: 'my/orders',
    title: 'My orders · SuperX',
    canActivate: [customerGuard],
    loadComponent: () => import('@/shop/my-orders-page').then((m) => m.MyOrdersPage),
  },
  {
    path: 'my/invoices',
    title: 'My invoices · SuperX',
    canActivate: [customerGuard],
    loadComponent: () => import('@/shop/my-invoices-page').then((m) => m.MyInvoicesPage),
  },
  {
    path: 'admin/orders',
    title: 'Orders · SuperX',
    canActivate: [permissionGuard('orders.view')],
    loadComponent: () => import('@/admin/orders-page').then((m) => m.OrdersPage),
  },
  {
    path: 'admin/invoices',
    title: 'Invoices · SuperX',
    canActivate: [permissionGuard('billing.manage')],
    loadComponent: () => import('@/admin/invoices-page').then((m) => m.InvoicesPage),
  },
  {
    path: 'admin/stock',
    title: 'Stock · SuperX',
    canActivate: [permissionGuard('stock.manage')],
    loadComponent: () => import('@/admin/stock-page').then((m) => m.StockPage),
  },
  {
    path: 'admin/clients',
    title: 'Clients · SuperX',
    canActivate: [permissionGuard('clients.manage')],
    loadComponent: () => import('@/admin/clients-page').then((m) => m.ClientsPage),
  },
  {
    path: 'admin/articles',
    title: 'Articles · SuperX',
    canActivate: [permissionGuard('catalog.manage')],
    loadComponent: () => import('@/admin/articles-page').then((m) => m.ArticlesPage),
  },
  {
    path: 'admin/users',
    title: 'Users · SuperX',
    canActivate: [permissionGuard('users.manage')],
    loadComponent: () => import('@/admin/users-page').then((m) => m.UsersPage),
  },
  { path: '**', redirectTo: 'shop' },
];
