import { CurrencyPipe, DatePipe, PercentPipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { Order } from '@/core/models';

/** The lines, totals and history of one order; used by the shop and the back office. */
@Component({
  selector: 'app-order-lines',
  imports: [CurrencyPipe, DatePipe, PercentPipe],
  template: `
    @let o = order();
    <table class="table lines">
      <thead>
        <tr>
          <th>Article</th>
          <th class="num">Qty</th>
          <th class="num">Unit price</th>
          <th class="num">VAT</th>
          <th class="num">Net</th>
        </tr>
      </thead>
      <tbody>
        @for (line of o.lines; track line.articleId) {
          <tr>
            <td>
              {{ line.name }} <span class="mono muted">{{ line.sku }}</span>
            </td>
            <td class="num">{{ line.quantity }}</td>
            <td class="num">{{ line.unitPrice | currency: 'EUR' }}</td>
            <td class="num">{{ line.vatRate | percent }}</td>
            <td class="num">{{ line.lineTotal | currency: 'EUR' }}</td>
          </tr>
        }
      </tbody>
    </table>
    <div class="footer">
      <ul class="history muted small">
        <li>Placed {{ o.placedAt | date: 'medium' }}</li>
        @if (o.confirmedAt) {
          <li>Confirmed {{ o.confirmedAt | date: 'medium' }}</li>
        }
        @if (o.shippedAt) {
          <li>Shipped {{ o.shippedAt | date: 'medium' }}</li>
        }
        @if (o.cancelledAt) {
          <li>Cancelled {{ o.cancelledAt | date: 'medium' }}: {{ o.cancellationReason }}</li>
        }
      </ul>
      <dl class="totals">
        <dt>Net</dt>
        <dd>{{ o.net | currency: 'EUR' }}</dd>
        <dt>VAT</dt>
        <dd>{{ o.vat | currency: 'EUR' }}</dd>
        <dt>Total</dt>
        <dd>
          <strong>{{ o.total | currency: 'EUR' }}</strong>
        </dd>
      </dl>
    </div>
  `,
  styles: `
    .lines {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 8px;
    }
    .footer {
      display: flex;
      justify-content: space-between;
      gap: 24px;
      margin-top: 12px;
    }
    .history {
      margin: 0;
      padding-left: 18px;
    }
    .totals {
      display: grid;
      grid-template-columns: auto auto;
      gap: 2px 16px;
      margin: 0;
      text-align: right;
    }
    .totals dt {
      color: var(--muted);
    }
    .totals dd {
      margin: 0;
      font-variant-numeric: tabular-nums;
    }
  `,
})
export class OrderLines {
  readonly order = input.required<Order>();
}
