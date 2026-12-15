import { CurrencyPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '@/core/api';
import { CartLine } from '@/core/models';
import { Session } from '@/core/session';
import { Toasts, attempt } from '@/core/toasts';

@Component({
  selector: 'app-cart-page',
  imports: [CurrencyPipe, RouterLink],
  template: `
    <div class="page-header">
      <div>
        <h1>Cart</h1>
        <p class="muted">Stock is reserved when you place the order, not before.</p>
      </div>
    </div>

    @if (session.cart().lines.length) {
      <div class="card">
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Article</th>
                <th class="num">Unit price</th>
                <th class="num">Quantity</th>
                <th class="num">Total</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (line of session.cart().lines; track line.articleId) {
                <tr>
                  <td>
                    <div>{{ line.name }}</div>
                    <div class="mono muted">{{ line.sku }}</div>
                  </td>
                  <td class="num">{{ line.unitPrice | currency: 'EUR' }}</td>
                  <td class="num">
                    <input
                      class="input input-sm"
                      type="number"
                      min="1"
                      max="99"
                      [attr.aria-label]="'Quantity of ' + line.name"
                      [value]="line.quantity"
                      (change)="changeQuantity(line, $event)"
                    />
                  </td>
                  <td class="num">{{ line.lineTotal | currency: 'EUR' }}</td>
                  <td class="actions">
                    <button
                      type="button"
                      class="btn btn-sm btn-danger"
                      [attr.aria-label]="'Remove ' + line.name"
                      (click)="remove(line)"
                    >
                      Remove
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="summary">
          <div>
            <span class="muted">Total (excl. VAT)</span>
            <strong class="total">{{ session.cart().total | currency: 'EUR' }}</strong>
          </div>
          <button
            type="button"
            class="btn btn-primary btn-lg"
            [disabled]="placing()"
            (click)="placeOrder()"
          >
            Place order
          </button>
        </div>
      </div>
    } @else {
      <div class="card empty">
        Your cart is empty. <a routerLink="/shop">Browse the catalog</a>.
      </div>
    }
  `,
  styles: `
    .summary {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      gap: 24px;
      padding: 16px 20px;
      border-top: 1px solid var(--border);
    }
    .summary div {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
    }
    .total {
      font-size: 20px;
    }
  `,
})
export class CartPage {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);
  readonly #router = inject(Router);
  protected readonly session = inject(Session);

  protected readonly placing = signal(false);

  protected async changeQuantity(line: CartLine, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const quantity = input.valueAsNumber;
    const clientId = this.session.clientId();
    if (!clientId || !Number.isInteger(quantity) || quantity < 0) {
      input.value = String(line.quantity);
      return;
    }
    const cart = await attempt(() =>
      this.#api.changeCartQuantity(clientId, line.articleId, quantity),
    );
    if (cart) {
      this.session.setCart(cart);
    } else {
      input.value = String(line.quantity);
    }
  }

  protected async remove(line: CartLine): Promise<void> {
    const clientId = this.session.clientId();
    const cart =
      clientId && (await attempt(() => this.#api.removeFromCart(clientId, line.articleId)));
    if (cart) {
      this.session.setCart(cart);
    }
  }

  protected async placeOrder(): Promise<void> {
    const clientId = this.session.clientId();
    if (!clientId) {
      return;
    }
    this.placing.set(true);
    const order = await attempt(() => this.#api.checkout(clientId));
    this.placing.set(false);
    if (order) {
      await this.session.refreshCart();
      this.#toasts.success(`Order ${order.number} placed. We'll confirm it shortly.`);
      await this.#router.navigate(['/my/orders']);
    }
  }
}
