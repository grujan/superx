import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { attempt } from '@/core/toasts';
import { Cart, Client } from '@/core/models';

const storageKey = 'superx.clientId';
const emptyCart: Cart = { lines: [], total: 0 };

/**
 * Who is shopping. Until login arrives (PR 4) you pick a client from a list; afterwards this
 * comes from the signed-in user's token.
 */
@Injectable({ providedIn: 'root' })
export class Session {
  readonly #api = inject(Api);

  readonly clients = signal<Client[]>([]);
  readonly clientId = signal<string | null>(readStoredClientId());
  readonly client = computed(() => this.clients().find((c) => c.id === this.clientId()) ?? null);
  readonly cart = signal<Cart>(emptyCart);
  readonly cartCount = computed(() =>
    this.cart().lines.reduce((count, line) => count + line.quantity, 0),
  );

  async loadClients(): Promise<void> {
    const clients = (await attempt(() => this.#api.clients())) ?? [];
    this.clients.set(clients);
    await this.select(this.client()?.id ?? clients[0]?.id ?? null);
  }

  async select(clientId: string | null): Promise<void> {
    this.clientId.set(clientId);
    try {
      if (clientId) {
        localStorage.setItem(storageKey, clientId);
      }
    } catch {
      // Storage can be unavailable (private mode); the selection just won't survive a reload.
    }
    await this.refreshCart();
  }

  async refreshCart(): Promise<void> {
    const clientId = this.clientId();
    this.cart.set(
      clientId ? ((await attempt(() => this.#api.cart(clientId))) ?? emptyCart) : emptyCart,
    );
  }

  setCart(cart: Cart): void {
    this.cart.set(cart);
  }
}

function readStoredClientId(): string | null {
  try {
    return localStorage.getItem(storageKey);
  } catch {
    return null;
  }
}
