import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { Invoice, InvoiceStatus, Paged } from '@/core/models';
import { Toasts, attempt } from '@/core/toasts';
import { InvoiceDetail } from '@/admin/invoice-detail';
import { Pager } from '@/shared/pager';
import { StatusBadge } from '@/shared/status-badge';

const statuses: (InvoiceStatus | null)[] = [null, 'Issued', 'PartiallyPaid', 'Paid', 'Credited'];

@Component({
  selector: 'app-invoices-page',
  imports: [CurrencyPipe, DatePipe, InvoiceDetail, Pager, StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>Invoices</h1>
        <p class="muted">Register bank transfers, issue credit notes, chase overdue invoices.</p>
      </div>
      <button type="button" class="btn" (click)="sendReminders()">Send overdue reminders</button>
    </div>

    <div class="toolbar">
      <div class="chips">
        @for (s of statuses; track s) {
          <button
            type="button"
            class="chip"
            [class.active]="s === status()"
            (click)="filter(s, overdueOnly())"
          >
            {{ s ? label(s) : 'All' }}
          </button>
        }
      </div>
      <label class="check">
        <input
          type="checkbox"
          [checked]="overdueOnly()"
          (change)="filter(status(), !overdueOnly())"
        />
        Overdue only
      </label>
    </div>

    @if (result(); as result) {
      @if (result.items.length) {
        <div class="card table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>Invoice</th>
                <th>Client</th>
                <th>Due</th>
                <th>Status</th>
                <th class="num">Total</th>
                <th class="num">Due</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (invoice of result.items; track invoice.id) {
                <tr [class.expanded]="invoice.id === expandedId()">
                  <td>
                    <div class="mono">{{ invoice.number }}</div>
                    <div class="muted small">
                      {{ invoice.paymentMethod === 'Card' ? 'Card' : 'Bank transfer' }}
                    </div>
                  </td>
                  <td>{{ invoice.clientName }}</td>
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
                    <button type="button" class="btn btn-sm" (click)="pdf(invoice)">PDF</button>
                    <button type="button" class="btn btn-sm" (click)="toggle(invoice.id)">
                      {{ invoice.id === expandedId() ? 'Hide' : 'Open' }}
                    </button>
                  </td>
                </tr>
                @if (invoice.id === expandedId()) {
                  <tr>
                    <td colspan="7" class="panel">
                      <app-invoice-detail [invoice]="invoice" (changed)="load()" />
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
        <div class="card empty">No invoices here.</div>
      }
    }
  `,
})
export class InvoicesPage implements OnInit {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);

  protected readonly statuses = statuses;
  protected readonly status = signal<InvoiceStatus | null>(null);
  protected readonly overdueOnly = signal(false);
  protected readonly result = signal<Paged<Invoice> | null>(null);
  protected readonly expandedId = signal<string | null>(null);

  ngOnInit(): void {
    void this.load(1);
  }

  protected label(status: InvoiceStatus): string {
    return status === 'PartiallyPaid' ? 'Partially paid' : status;
  }

  protected filter(status: InvoiceStatus | null, overdueOnly: boolean): void {
    this.status.set(status);
    this.overdueOnly.set(overdueOnly);
    this.expandedId.set(null);
    void this.load(1);
  }

  protected async pdf(invoice: Invoice): Promise<void> {
    await attempt(() => this.#api.invoicePdf(invoice.id, invoice.number));
  }

  protected toggle(id: string): void {
    this.expandedId.update((current) => (current === id ? null : id));
  }

  protected async load(page = this.result()?.page ?? 1): Promise<void> {
    const result = await attempt(() =>
      this.#api.invoices({
        status: this.status(),
        overdueOnly: this.overdueOnly(),
        page,
        pageSize: 15,
      }),
    );
    if (result) {
      this.result.set(result);
    }
  }

  protected async sendReminders(): Promise<void> {
    const result = await attempt(() => this.#api.sendOverdueReminders());
    if (result) {
      this.#toasts.success(
        result.sent ? `${result.sent} reminder(s) sent.` : 'No invoice is overdue.',
      );
    }
  }
}
