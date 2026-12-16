import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { Order, Paged } from '@/core/models';
import { attempt } from '@/core/toasts';
import { OrderLines } from '@/shared/order-lines';
import { Pager } from '@/shared/pager';
import { StatusBadge } from '@/shared/status-badge';

@Component({
  selector: 'app-my-orders-page',
  imports: [CurrencyPipe, DatePipe, OrderLines, Pager, StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>My orders</h1>
        <p class="muted">Newest first. We confirm orders within one working day.</p>
      </div>
    </div>

    @if (result(); as result) {
      @if (result.items.length) {
        <div class="card table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Order</th>
                <th>Placed</th>
                <th>Status</th>
                <th class="num">Total</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (order of result.items; track order.id) {
                <tr [class.expanded]="order.id === expandedId()">
                  <td class="mono">{{ order.number }}</td>
                  <td>{{ order.placedAt | date: 'medium' }}</td>
                  <td><app-status-badge [status]="order.status" /></td>
                  <td class="num">{{ order.total | currency: 'EUR' }}</td>
                  <td class="actions">
                    <button type="button" class="btn btn-sm" (click)="toggle(order.id)">
                      {{ order.id === expandedId() ? 'Hide' : 'Details' }}
                    </button>
                  </td>
                </tr>
                @if (order.id === expandedId()) {
                  <tr>
                    <td colspan="5" class="panel">
                      <app-order-lines [order]="order" />
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>
        <app-pager
          [page]="result.page"
          [totalPages]="result.totalPages"
          (pageChange)="load($event)"
        />
      } @else {
        <div class="card empty">No orders yet.</div>
      }
    }
  `,
})
export class MyOrdersPage implements OnInit {
  readonly #api = inject(Api);

  protected readonly result = signal<Paged<Order> | null>(null);
  protected readonly expandedId = signal<string | null>(null);

  ngOnInit(): void {
    void this.load(1);
  }

  protected toggle(id: string): void {
    this.expandedId.update((current) => (current === id ? null : id));
  }

  protected async load(page: number): Promise<void> {
    const result = await attempt(() => this.#api.myOrders({ page, pageSize: 10 }));
    if (result) {
      this.result.set(result);
    }
  }
}
