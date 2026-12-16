import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Auth, backOffice } from '@/core/auth';
import { ShoppingCart } from '@/core/cart';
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
            @if (auth.isCustomer()) {
              <a routerLink="/cart" routerLinkActive="active">
                Cart
                @if (shoppingCart.count()) {
                  <span class="count">{{ shoppingCart.count() }}</span>
                }
              </a>
              <a routerLink="/my/orders" routerLinkActive="active">My orders</a>
              <a routerLink="/my/invoices" routerLinkActive="active">My invoices</a>
            }
          </div>
          @if (backOfficePages().length) {
            <div class="nav-group">
              <span class="nav-label">Back office</span>
              @for (page of backOfficePages(); track page.path) {
                <a [routerLink]="page.path" routerLinkActive="active">{{ page.label }}</a>
              }
            </div>
          }
        </nav>

        @if (auth.user(); as user) {
          <div class="account">
            <span class="who">
              <strong>{{ user.name }}</strong>
              <span class="muted small">{{ user.role }}</span>
            </span>
            <button type="button" class="btn btn-sm" (click)="auth.signOut()">Sign out</button>
          </div>
        } @else {
          <a class="btn btn-primary btn-sm" routerLink="/sign-in">Sign in</a>
        }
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
    .account {
      display: flex;
      align-items: center;
      gap: 12px;
    }
    .who {
      display: grid;
      text-align: right;
      line-height: 1.2;
    }
    .content {
      max-width: 1240px;
      margin: 0 auto;
      padding: 28px 24px 64px;
    }
  `,
})
export class App {
  protected readonly auth = inject(Auth);
  protected readonly shoppingCart = inject(ShoppingCart);

  /** Only the back-office pages this user may open. */
  protected readonly backOfficePages = computed(() =>
    this.auth.user() ? backOffice.filter((page) => this.auth.can(page.permission)) : [],
  );
}
