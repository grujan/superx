import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import { Api } from '@/core/api';
import { CreditNote, Invoice, Paged } from '@/core/models';
import { Session } from '@/core/session';
import { attempt } from '@/core/toasts';
import { Pager } from '@/shared/pager';
import { StatusBadge } from '@/shared/status-badge';

@Component({
  selector: 'app-my-invoices-page',
  imports: [CurrencyPipe, DatePipe, Pager, StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>My invoices</h1>
        <p class="muted">
          @if (session.client()?.paymentMethod === 'Card') {
            Your card is charged when we confirm an order.
          } @else {
            Pay by bank transfer within {{ session.client()?.paymentTermDays }} days.
          }
        </p>
      </div>
    </div>

    @if (invoices(); as invoices) {
      @if (invoices.items.length) {
        <div class="card table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Invoice</th>
                <th>Order</th>
                <th>Issued</th>
                <th>Due</th>
                <th>Status</th>
                <th class="num">Total</th>
                <th class="num">Amount due</th>
              </tr>
            </thead>
            <tbody>
              @for (invoice of invoices.items; track invoice.id) {
                <tr>
                  <td class="mono">{{ invoice.number }}</td>
                  <td class="mono">{{ invoice.orderNumber }}</td>
                  <td>{{ invoice.issuedAt | date }}</td>
                  <td>{{ invoice.dueDate | date }}</td>
                  <td>
                    <app-status-badge [status]="invoice.status" />
                    @if (invoice.isOverdue) {
                      <app-status-badge status="Overdue" />
                    }
                  </td>
                  <td class="num">{{ invoice.total | currency: 'EUR' }}</td>
                  <td class="num">{{ invoice.amountDue | currency: 'EUR' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <app-pager
          [page]="invoices.page"
          [totalPages]="invoices.totalPages"
          (pageChange)="load($event)"
        />
      } @else {
        <div class="card empty">
          No invoices yet. An invoice is issued when we confirm your order.
        </div>
      }
    }

    @if (creditNotes().length) {
      <h2 class="section-title">Credit notes</h2>
      <div class="card table-wrap">
        <table class="table">
          <thead>
            <tr>
              <th>Credit note</th>
              <th>Invoice</th>
              <th>Issued</th>
              <th>Reason</th>
              <th class="num">Total</th>
            </tr>
          </thead>
          <tbody>
            @for (note of creditNotes(); track note.id) {
              <tr>
                <td class="mono">{{ note.number }}</td>
                <td class="mono">{{ note.invoiceNumber }}</td>
                <td>{{ note.issuedAt | date }}</td>
                <td>{{ note.reason }}</td>
                <td class="num">{{ note.total | currency: 'EUR' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
  `,
  styles: `
    .section-title {
      margin: 32px 0 12px;
    }
  `,
})
export class MyInvoicesPage {
  readonly #api = inject(Api);
  protected readonly session = inject(Session);

  protected readonly invoices = signal<Paged<Invoice> | null>(null);
  protected readonly creditNotes = signal<CreditNote[]>([]);

  constructor() {
    effect(() => {
      this.session.clientId();
      untracked(() => void this.load(1));
    });
  }

  protected async load(page: number): Promise<void> {
    const clientId = this.session.clientId();
    if (!clientId) {
      return;
    }
    const [invoices, creditNotes] = await Promise.all([
      attempt(() => this.#api.invoices({ clientId, page, pageSize: 10 })),
      attempt(() => this.#api.creditNotes({ clientId })),
    ]);
    if (clientId === this.session.clientId()) {
      this.invoices.set(invoices ?? null);
      this.creditNotes.set(creditNotes ?? []);
    }
  }
}
