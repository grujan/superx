import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '@/core/api';
import { ConfirmOrderResult, Order, OrderStatus, Paged } from '@/core/models';
import { Toasts, attempt, succeeded } from '@/core/toasts';
import { OrderLines } from '@/shared/order-lines';
import { Pager } from '@/shared/pager';
import { StatusBadge } from '@/shared/status-badge';

const statuses: (OrderStatus | null)[] = [null, 'Pending', 'Confirmed', 'Shipped', 'Cancelled'];

@Component({
  selector: 'app-orders-page',
  imports: [CurrencyPipe, DatePipe, FormsModule, OrderLines, Pager, StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>Orders</h1>
        <p class="muted">
          Stock is reserved at checkout. Confirming issues the invoice and charges card clients.
        </p>
      </div>
    </div>

    <div class="chips toolbar">
      @for (s of statuses; track s) {
        <button type="button" class="chip" [class.active]="s === status()" (click)="filter(s)">
          {{ s ?? 'All' }}
        </button>
      }
    </div>

    @if (result(); as result) {
      @if (result.items.length) {
        <div class="card table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Order</th>
                <th>Client</th>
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
                  <td>{{ order.clientName }}</td>
                  <td>{{ order.placedAt | date: 'short' }}</td>
                  <td><app-status-badge [status]="order.status" /></td>
                  <td class="num">{{ order.total | currency: 'EUR' }}</td>
                  <td>
                    <div class="actions">
                      @if (order.status === 'Pending') {
                        <button
                          type="button"
                          class="btn btn-sm btn-primary"
                          [disabled]="busy()"
                          (click)="confirm(order)"
                        >
                          Confirm
                        </button>
                      }
                      @if (order.status === 'Confirmed') {
                        <button
                          type="button"
                          class="btn btn-sm btn-primary"
                          [disabled]="busy()"
                          (click)="ship(order)"
                        >
                          Ship
                        </button>
                      }
                      <button type="button" class="btn btn-sm" (click)="toggle(order.id)">
                        {{ order.id === expandedId() ? 'Hide' : 'Details' }}
                      </button>
                    </div>
                  </td>
                </tr>
                @if (order.id === expandedId()) {
                  <tr>
                    <td colspan="6" class="panel">
                      <app-order-lines [order]="order" />
                      @if (order.status === 'Pending' || order.status === 'Confirmed') {
                        <form class="cancel" (ngSubmit)="cancel(order)">
                          <input
                            class="input"
                            name="reason"
                            placeholder="Reason for cancelling"
                            aria-label="Reason for cancelling"
                            required
                            maxlength="500"
                            [(ngModel)]="cancelReason"
                          />
                          <button
                            type="submit"
                            class="btn btn-danger"
                            [disabled]="busy() || !cancelReason().trim()"
                          >
                            Cancel order
                          </button>
                          @if (order.status === 'Confirmed') {
                            <span class="muted small"
                              >Issues a credit note for the invoice and refunds card payments.</span
                            >
                          }
                        </form>
                      }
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
        <div class="card empty">No orders here.</div>
      }
    }
  `,
  styles: `
    .cancel {
      display: flex;
      align-items: center;
      gap: 8px;
      margin-top: 16px;
    }
    .cancel .input {
      width: min(360px, 100%);
    }
  `,
})
export class OrdersPage implements OnInit {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);

  protected readonly statuses = statuses;
  protected readonly status = signal<OrderStatus | null>('Pending');
  protected readonly result = signal<Paged<Order> | null>(null);
  protected readonly expandedId = signal<string | null>(null);
  protected readonly cancelReason = signal('');
  protected readonly busy = signal(false);

  ngOnInit(): void {
    void this.load(1);
  }

  protected filter(status: OrderStatus | null): void {
    this.status.set(status);
    this.expandedId.set(null);
    void this.load(1);
  }

  protected toggle(id: string): void {
    this.expandedId.update((current) => (current === id ? null : id));
    this.cancelReason.set('');
  }

  protected async load(page = this.result()?.page ?? 1): Promise<void> {
    const result = await attempt(() =>
      this.#api.orders({ status: this.status(), page, pageSize: 15 }),
    );
    if (result) {
      this.result.set(result);
    }
  }

  protected async confirm(order: Order): Promise<void> {
    const result = await this.#run(() => this.#api.confirmOrder(order.id));
    if (result) {
      this.#toasts.success(describeConfirmation(result));
    }
  }

  protected async ship(order: Order): Promise<void> {
    if (await this.#run(() => succeeded(() => this.#api.shipOrder(order.id)))) {
      this.#toasts.success(`Order ${order.number} shipped.`);
    }
  }

  protected async cancel(order: Order): Promise<void> {
    const reason = this.cancelReason().trim();
    const done = await this.#run(async () => ({
      creditNote: await this.#api.cancelOrder(order.id, reason),
    }));
    if (done) {
      const creditNote = done.creditNote ? ` Credit note ${done.creditNote.number} issued.` : '';
      this.#toasts.success(`Order ${order.number} cancelled.${creditNote}`);
      this.expandedId.set(null);
    }
  }

  async #run<T>(action: () => Promise<T>): Promise<T | undefined> {
    this.busy.set(true);
    const result = await attempt(action);
    this.busy.set(false);
    await this.load();
    return result;
  }
}

function describeConfirmation(result: ConfirmOrderResult): string {
  const invoice = `Order ${result.orderNumber} confirmed, invoice ${result.invoiceNumber}`;
  if (result.invoiceStatus === 'Paid') {
    return `${invoice} paid by card.`;
  }
  const due = new Date(result.dueDate).toLocaleDateString();
  return `${invoice} issued: ${result.amountDue.toFixed(2)} EUR due by ${due}.`;
}
