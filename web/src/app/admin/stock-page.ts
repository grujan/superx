import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { Stock } from '@/core/models';
import { Toasts, attempt } from '@/core/toasts';
import { StatusBadge } from '@/shared/status-badge';

@Component({
  selector: 'app-stock-page',
  imports: [StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>Stock</h1>
        <p class="muted">
          Available = on hand − reserved for open orders. Low stock alerts go to the warehouse.
        </p>
      </div>
      <label class="check">
        <input type="checkbox" [checked]="lowOnly()" (change)="toggleLowOnly()" />
        Low stock only
      </label>
    </div>

    @if (rows().length) {
      <div class="card table-wrap">
        <table class="table">
          <thead>
            <tr>
              <th>Article</th>
              <th class="num">On hand</th>
              <th class="num">Reserved</th>
              <th class="num">Available</th>
              <th class="num">Reorder at</th>
              <th></th>
              <th class="num">Restock</th>
            </tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.articleId) {
              <tr>
                <td>
                  <div>{{ row.name }}</div>
                  <div class="mono muted">{{ row.sku }}</div>
                </td>
                <td class="num">{{ row.onHand }}</td>
                <td class="num">{{ row.reserved }}</td>
                <td class="num">
                  <strong>{{ row.available }}</strong>
                </td>
                <td class="num">{{ row.reorderLevel }}</td>
                <td>
                  @if (row.isLow) {
                    <app-status-badge status="Low" />
                  }
                </td>
                <td>
                  <form class="actions" (submit)="restock(row, quantity); $event.preventDefault()">
                    <input
                      #quantity
                      class="input input-sm"
                      type="number"
                      min="1"
                      max="100000"
                      value="10"
                      [attr.aria-label]="'Quantity to restock of ' + row.sku"
                    />
                    <button type="submit" class="btn btn-sm">Restock</button>
                  </form>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    } @else if (loaded()) {
      <div class="card empty">{{ lowOnly() ? 'Nothing is low on stock.' : 'No stock yet.' }}</div>
    }
  `,
})
export class StockPage implements OnInit {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);

  protected readonly lowOnly = signal(false);
  protected readonly loaded = signal(false);
  readonly #stock = signal<Stock[]>([]);
  readonly #names = signal(new Map<string, string>());

  protected readonly rows = computed(() =>
    this.#stock().map((stock) => ({
      ...stock,
      name: this.#names().get(stock.articleId) ?? stock.sku,
    })),
  );

  async ngOnInit(): Promise<void> {
    await this.load();
    const articles = await attempt(() =>
      this.#api.articles({ includeInactive: true, pageSize: 100 }),
    );
    this.#names.set(new Map(articles?.items.map((a) => [a.id, a.name])));
  }

  protected toggleLowOnly(): void {
    this.lowOnly.update((value) => !value);
    void this.load();
  }

  protected async load(): Promise<void> {
    const stock = await attempt(() => this.#api.stock(this.lowOnly()));
    this.#stock.set(stock ?? []);
    this.loaded.set(true);
  }

  protected async restock(row: Stock, input: HTMLInputElement): Promise<void> {
    const quantity = input.valueAsNumber;
    if (!Number.isInteger(quantity) || quantity < 1) {
      this.#toasts.error('Enter a whole number of at least 1.');
      return;
    }
    const updated = await attempt(() =>
      this.#api.restock(row.articleId, quantity, 'Manual restock'),
    );
    if (updated) {
      this.#toasts.success(`${row.sku}: ${quantity} received, ${updated.available} available.`);
      await this.load();
    }
  }
}
