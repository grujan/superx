import { CurrencyPipe, DatePipe } from '@angular/common';
import {
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '@/core/api';
import { CreditNote, Invoice, InvoiceLine } from '@/core/models';
import { Toasts, attempt } from '@/core/toasts';

/** Lines and payments of one invoice, with forms to register a payment and to issue a credit note. */
@Component({
  selector: 'app-invoice-detail',
  imports: [CurrencyPipe, DatePipe, FormsModule],
  template: `
    @let inv = invoice();
    <div class="grid">
      <section>
        <h2>Lines</h2>
        <table class="table box">
          <thead>
            <tr>
              <th>Article</th>
              <th class="num">Qty</th>
              <th class="num">Credited</th>
              <th class="num">Net</th>
              <th class="num">Credit qty</th>
            </tr>
          </thead>
          <tbody>
            @for (line of inv.lines; track line.id) {
              <tr>
                <td>
                  {{ line.name }} <span class="mono muted">{{ line.sku }}</span>
                </td>
                <td class="num">{{ line.quantity }}</td>
                <td class="num">{{ line.creditedQuantity }}</td>
                <td class="num">{{ line.lineTotal | currency: 'EUR' }}</td>
                <td class="num">
                  <input
                    class="input input-sm"
                    type="number"
                    min="0"
                    [max]="creditable(line)"
                    [disabled]="!creditable(line)"
                    [attr.aria-label]="'Quantity to credit of ' + line.name"
                    [value]="creditQuantity(line)"
                    (input)="setCreditQuantity(line, $event)"
                  />
                </td>
              </tr>
            }
          </tbody>
        </table>

        @if (canCredit()) {
          <form class="row" (ngSubmit)="issueCreditNote()">
            <input
              class="input grow"
              name="creditReason"
              placeholder="Reason, e.g. returned by the client"
              aria-label="Credit note reason"
              maxlength="500"
              [(ngModel)]="creditReason"
            />
            <label class="check">
              <input type="checkbox" name="returnToStock" [(ngModel)]="returnToStock" />
              Back in stock
            </label>
            <button
              type="submit"
              class="btn"
              [disabled]="busy() || !creditLines().length || !creditReason().trim()"
            >
              Issue credit note
            </button>
          </form>
        }

        @if (creditNotes.hasValue() && creditNotes.value().length) {
          <h2 class="credit-notes">Credit notes</h2>
          @for (note of creditNotes.value(); track note.id) {
            <div class="entry small">
              <span>
                <span class="mono">{{ note.number }}</span> · {{ note.issuedAt | date }} ·
                {{ note.reason }}
              </span>
              <span class="amount-pdf">
                {{ note.total | currency: 'EUR' }}
                <button type="button" class="btn btn-sm" (click)="creditNotePdf(note)">PDF</button>
              </span>
            </div>
          }
        }
      </section>

      <section>
        <h2>Payments</h2>
        <dl class="totals">
          <dt>Total</dt>
          <dd>{{ inv.total | currency: 'EUR' }}</dd>
          <dt>Paid</dt>
          <dd>{{ inv.paid | currency: 'EUR' }}</dd>
          <dt>Credited</dt>
          <dd>{{ inv.credited | currency: 'EUR' }}</dd>
          <dt>Amount due</dt>
          <dd>
            <strong>{{ inv.amountDue | currency: 'EUR' }}</strong>
          </dd>
          @if (inv.refundDue) {
            <dt>Refund due</dt>
            <dd>
              <strong>{{ inv.refundDue | currency: 'EUR' }}</strong>
            </dd>
          }
        </dl>

        @for (payment of inv.payments; track $index) {
          <div class="entry small">
            <span>{{ payment.receivedAt | date: 'short' }} · {{ payment.reference }}</span>
            <span [class.refund]="payment.isRefund">
              {{ payment.isRefund ? '−' : '' }}{{ payment.amount | currency: 'EUR' }}
            </span>
          </div>
        } @empty {
          <p class="muted small">No payments yet.</p>
        }

        @if (inv.paymentMethod === 'BankTransfer' && inv.amountDue > 0) {
          <form class="row" (ngSubmit)="registerPayment()">
            <input
              class="input amount"
              type="number"
              name="amount"
              min="0.01"
              step="0.01"
              aria-label="Amount received"
              [(ngModel)]="paymentAmount"
            />
            <input
              class="input grow"
              name="reference"
              placeholder="Bank reference"
              aria-label="Bank reference"
              maxlength="100"
              [(ngModel)]="paymentReference"
            />
            <button
              type="submit"
              class="btn btn-primary"
              [disabled]="busy() || !(paymentAmount() > 0) || !paymentReference().trim()"
            >
              Register payment
            </button>
          </form>
        }
      </section>
    </div>
  `,
  styles: `
    .grid {
      display: grid;
      grid-template-columns: 3fr 2fr;
      gap: 24px;
    }
    @media (max-width: 900px) {
      .grid {
        grid-template-columns: 1fr;
      }
    }
    h2 {
      margin-bottom: 10px;
    }
    .box {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 8px;
    }
    .row {
      display: flex;
      align-items: center;
      gap: 8px;
      margin-top: 12px;
      flex-wrap: wrap;
    }
    .grow {
      flex: 1;
      min-width: 160px;
    }
    .amount {
      width: 120px;
    }
    .totals {
      display: grid;
      grid-template-columns: 1fr auto;
      gap: 2px 16px;
      margin: 0 0 12px;
    }
    .totals dt {
      color: var(--muted);
    }
    .totals dd {
      margin: 0;
      text-align: right;
      font-variant-numeric: tabular-nums;
    }
    .entry {
      display: flex;
      justify-content: space-between;
      padding: 6px 0;
      border-top: 1px solid var(--border);
    }
    .credit-notes {
      margin-top: 24px;
    }
    .amount-pdf {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .refund {
      color: var(--danger);
    }
  `,
})
export class InvoiceDetail {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);

  readonly invoice = input.required<Invoice>();
  readonly changed = output();

  protected readonly busy = signal(false);
  protected readonly paymentAmount = linkedSignal(() => this.invoice().amountDue);
  protected readonly paymentReference = signal('');
  protected readonly creditQuantities = linkedSignal<Invoice, Partial<Record<string, number>>>({
    source: this.invoice,
    computation: () => ({}),
  });
  /** The invoice's credit notes, loaded again whenever the page reloads the invoice. */
  protected readonly creditNotes = resource({
    params: () => this.invoice(),
    loader: ({ params }) => this.#api.creditNotes({ invoiceId: params.id }),
  });
  protected readonly creditReason = signal('');
  protected readonly returnToStock = signal(true);

  protected readonly canCredit = computed(() =>
    this.invoice().lines.some((line) => this.creditable(line) > 0),
  );
  protected readonly creditLines = computed(() =>
    Object.entries(this.creditQuantities()).flatMap(([invoiceLineId, quantity]) =>
      quantity ? [{ invoiceLineId, quantity }] : [],
    ),
  );

  protected async creditNotePdf(note: CreditNote): Promise<void> {
    await attempt(() => this.#api.creditNotePdf(note.id, note.number));
  }

  protected creditQuantity(line: InvoiceLine): number {
    return this.creditQuantities()[line.id] ?? 0;
  }

  protected creditable(line: InvoiceLine): number {
    return line.quantity - line.creditedQuantity;
  }

  protected setCreditQuantity(line: InvoiceLine, event: Event): void {
    const value = (event.target as HTMLInputElement).valueAsNumber;
    const quantity = Number.isFinite(value)
      ? Math.min(Math.max(Math.trunc(value), 0), this.creditable(line))
      : 0;
    this.creditQuantities.update((quantities) => ({ ...quantities, [line.id]: quantity }));
  }

  protected async registerPayment(): Promise<void> {
    const invoice = this.invoice();
    const done = await this.#run(() =>
      this.#api.registerPayment(invoice.id, this.paymentAmount(), this.paymentReference().trim()),
    );
    if (done) {
      this.paymentReference.set('');
      this.#toasts.success(`Payment registered on ${invoice.number}.`);
    }
  }

  protected async issueCreditNote(): Promise<void> {
    const invoice = this.invoice();
    const creditNote = await this.#run(() =>
      this.#api.issueCreditNote(invoice.id, {
        lines: this.creditLines(),
        reason: this.creditReason().trim(),
        returnToStock: this.returnToStock(),
      }),
    );
    if (creditNote) {
      this.creditReason.set('');
      this.#toasts.success(
        `Credit note ${creditNote.number} issued for ${creditNote.total.toFixed(2)} EUR.`,
      );
    }
  }

  async #run<T>(action: () => Promise<T>): Promise<T | undefined> {
    this.busy.set(true);
    const result = await attempt(action);
    this.busy.set(false);
    if (result !== undefined) {
      this.changed.emit();
    }
    return result;
  }
}
