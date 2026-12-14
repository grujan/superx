import { Routes } from '@angular/router';

// Every page is lazy-loaded: its code is only downloaded when you first open it.
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'shop' },
  {
    path: 'shop',
    title: 'Catalog · SuperX',
    loadComponent: () => import('@/shop/catalog-page').then((m) => m.CatalogPage),
  },
  {
    path: 'cart',
    title: 'Cart · SuperX',
    loadComponent: () => import('@/shop/cart-page').then((m) => m.CartPage),
  },
  {
    path: 'my/orders',
    title: 'My orders · SuperX',
    loadComponent: () => import('@/shop/my-orders-page').then((m) => m.MyOrdersPage),
  },
  {
    path: 'my/invoices',
    title: 'My invoices · SuperX',
    loadComponent: () => import('@/shop/my-invoices-page').then((m) => m.MyInvoicesPage),
  },
  {
    path: 'admin/orders',
    title: 'Orders · SuperX',
    loadComponent: () => import('@/admin/orders-page').then((m) => m.OrdersPage),
  },
  {
    path: 'admin/invoices',
    title: 'Invoices · SuperX',
    loadComponent: () => import('@/admin/invoices-page').then((m) => m.InvoicesPage),
  },
  {
    path: 'admin/stock',
    title: 'Stock · SuperX',
    loadComponent: () => import('@/admin/stock-page').then((m) => m.StockPage),
  },
  {
    path: 'admin/clients',
    title: 'Clients · SuperX',
    loadComponent: () => import('@/admin/clients-page').then((m) => m.ClientsPage),
  },
  {
    path: 'admin/articles',
    title: 'Articles · SuperX',
    loadComponent: () => import('@/admin/articles-page').then((m) => m.ArticlesPage),
  },
  { path: '**', redirectTo: 'shop' },
];
