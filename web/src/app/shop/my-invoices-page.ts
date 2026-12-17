import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { Client, CreditNote, Invoice, Paged } from '@/core/models';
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
        @if (client(); as client) {
          <p class="muted">
            @if (client.paymentMethod === 'Card') {
              Your card is charged when we confirm an order.
            } @else {
              Pay by bank transfer within {{ client.paymentTermDays }} days.
            }
          </p>
        }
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
                <th></th>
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
                  <td class="actions">
                    <button type="button" class="btn btn-sm" (click)="invoicePdf(invoice)">
                      PDF
                    </button>
                  </td>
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
              <th></th>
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
                <td class="actions">
                  <button type="button" class="btn btn-sm" (click)="creditNotePdf(note)">
                    PDF
                  </button>
                </td>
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
export class MyInvoicesPage implements OnInit {
  readonly #api = inject(Api);

  protected readonly client = signal<Client | null>(null);
  protected readonly invoices = signal<Paged<Invoice> | null>(null);
  protected readonly creditNotes = signal<CreditNote[]>([]);

  async ngOnInit(): Promise<void> {
    void this.load(1);
    const [profile, creditNotes] = await Promise.all([
      attempt(() => this.#api.profile()),
      attempt(() => this.#api.myCreditNotes()),
    ]);
    this.client.set(profile?.client ?? null);
    this.creditNotes.set(creditNotes ?? []);
  }

  protected async invoicePdf(invoice: Invoice): Promise<void> {
    await attempt(() => this.#api.myInvoicePdf(invoice.id, invoice.number));
  }

  protected async creditNotePdf(note: CreditNote): Promise<void> {
    await attempt(() => this.#api.myCreditNotePdf(note.id, note.number));
  }

  protected async load(page: number): Promise<void> {
    const invoices = await attempt(() => this.#api.myInvoices({ page, pageSize: 10 }));
    if (invoices) {
      this.invoices.set(invoices);
    }
  }
}
