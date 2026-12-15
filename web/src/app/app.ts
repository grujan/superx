import { Component, OnInit, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Session } from '@/core/session';
import { ToastHost } from '@/shared/toast-host';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ToastHost],
  template: `
    <header class="topbar">
      <div class="topbar-inner">
        <a class="brand" routerLink="/shop">Super<span>X</span></a>

        <nav class="nav">
          <div class="nav-group">
            <span class="nav-label">Shop</span>
            <a routerLink="/shop" routerLinkActive="active">Catalog</a>
            <a routerLink="/cart" routerLinkActive="active">
              Cart
              @if (session.cartCount()) {
                <span class="count">{{ session.cartCount() }}</span>
              }
            </a>
            <a routerLink="/my/orders" routerLinkActive="active">My orders</a>
            <a routerLink="/my/invoices" routerLinkActive="active">My invoices</a>
          </div>
          <div class="nav-group">
            <span class="nav-label">Back office</span>
            <a routerLink="/admin/orders" routerLinkActive="active">Orders</a>
            <a routerLink="/admin/invoices" routerLinkActive="active">Invoices</a>
            <a routerLink="/admin/stock" routerLinkActive="active">Stock</a>
            <a routerLink="/admin/clients" routerLinkActive="active">Clients</a>
            <a routerLink="/admin/articles" routerLinkActive="active">Articles</a>
          </div>
        </nav>

        <!-- Replaced by the signed-in user once login arrives (PR 4). -->
        <label class="acting-as">
          <span>Shopping as</span>
          <select class="input" (change)="onClientChange($event)">
            @for (client of session.clients(); track client.id) {
              <option [value]="client.id" [selected]="client.id === session.clientId()">
                {{ client.name }}
              </option>
            }
          </select>
        </label>
      </div>
    </header>

    <main class="content">
      <router-outlet />
    </main>

    <app-toast-host />
  `,
  styles: `
    .topbar {
      position: sticky;
      top: 0;
      z-index: 10;
      background: var(--surface);
      border-bottom: 1px solid var(--border);
    }
    .topbar-inner {
      display: flex;
      align-items: center;
      gap: 28px;
      max-width: 1240px;
      margin: 0 auto;
      padding: 10px 24px;
      flex-wrap: wrap;
    }
    .brand {
      font-size: 20px;
      font-weight: 800;
      letter-spacing: -0.02em;
      color: var(--text);
      text-decoration: none;
    }
    .brand span {
      color: var(--primary);
    }
    .nav {
      display: flex;
      gap: 24px;
      flex-wrap: wrap;
      flex: 1;
    }
    .nav-group {
      display: flex;
      align-items: center;
      gap: 2px;
    }
    .nav-group + .nav-group {
      padding-left: 24px;
      border-left: 1px solid var(--border);
    }
    .nav-group a {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 6px 10px;
      border-radius: 8px;
      color: var(--muted);
      font-weight: 500;
      text-decoration: none;
    }
    .nav-group a:hover {
      color: var(--text);
      background: #f3f4f6;
    }
    .nav-group a.active {
      color: var(--primary);
      background: var(--primary-soft);
    }
    .nav-label {
      margin-right: 6px;
      font-size: 11px;
      font-weight: 600;
      letter-spacing: 0.06em;
      text-transform: uppercase;
      color: #9ca3af;
    }
    .count {
      min-width: 18px;
      padding: 0 5px;
      border-radius: 999px;
      background: var(--primary);
      color: #fff;
      font-size: 11px;
      font-weight: 700;
      line-height: 18px;
      text-align: center;
    }
    .acting-as {
      display: flex;
      align-items: center;
      gap: 8px;
      color: var(--muted);
      font-size: 13px;
    }
    .acting-as select {
      min-width: 180px;
    }
    .content {
      max-width: 1240px;
      margin: 0 auto;
      padding: 28px 24px 64px;
    }
  `,
})
export class App implements OnInit {
  protected readonly session = inject(Session);

  ngOnInit(): void {
    void this.session.loadClients();
  }

  protected onClientChange(event: Event): void {
    void this.session.select((event.target as HTMLSelectElement).value);
  }
}
