import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Api } from '@/core/api';
import { Auth } from '@/core/auth';
import { Cart } from '@/core/models';
import { attempt } from '@/core/toasts';

const emptyCart: Cart = { lines: [], total: 0 };

/** The signed-in customer's cart, kept in sync for the badge in the menu. Staff have none. */
@Injectable({ providedIn: 'root' })
export class ShoppingCart {
  readonly #api = inject(Api);

  readonly cart = signal<Cart>(emptyCart);
  readonly count = computed(() =>
    this.cart().lines.reduce((count, line) => count + line.quantity, 0),
  );

  constructor() {
    const auth = inject(Auth);
    effect(() => {
      const customer = auth.isCustomer();
      untracked(() => (customer ? void this.refresh() : this.cart.set(emptyCart)));
    });
  }

  async refresh(): Promise<void> {
    this.cart.set((await attempt(() => this.#api.cart())) ?? emptyCart);
  }

  set(cart: Cart): void {
    this.cart.set(cart);
  }
}
