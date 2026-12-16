import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { Client } from '@/core/models';
import { Toasts, attempt, succeeded } from '@/core/toasts';
import { RegisterClientForm } from '@/admin/register-client-form';
import { StatusBadge } from '@/shared/status-badge';

@Component({
  selector: 'app-clients-page',
  imports: [CurrencyPipe, RegisterClientForm, StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>Clients</h1>
        <p class="muted">
          Individuals pay by card when we confirm. Companies get an invoice with payment terms.
        </p>
      </div>
      <button type="button" class="btn btn-primary" (click)="registering.set(!registering())">
        {{ registering() ? 'Close' : 'Register client' }}
      </button>
    </div>

    @if (registering()) {
      <app-register-client-form (registered)="onRegistered($event)" />
    }

    <div class="card table-wrap">
      <table class="table">
        <thead>
          <tr>
            <th>Name</th>
            <th>Email</th>
            <th>City</th>
            <th>Payment</th>
            <th class="num">Credit limit</th>
            <th></th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          @for (client of clients(); track client.id) {
            <tr>
              <td>
                <div>{{ client.name }}</div>
                @if (client.vatNumber) {
                  <div class="mono muted">{{ client.vatNumber }}</div>
                }
              </td>
              <td>{{ client.email }}</td>
              <td>{{ client.billingAddress.city }}, {{ client.billingAddress.country }}</td>
              <td>
                @if (client.paymentMethod === 'Card') {
                  Card
                } @else {
                  Bank transfer, {{ client.paymentTermDays }} days
                }
              </td>
              <td class="num">
                @if (client.paymentMethod === 'BankTransfer') {
                  {{ client.creditLimit | currency: 'EUR' }}
                }
              </td>
              <td>
                @if (client.isBlocked) {
                  <app-status-badge status="Blocked" [title]="client.blockReason ?? ''" />
                }
              </td>
              <td class="actions">
                @if (client.isBlocked) {
                  <button type="button" class="btn btn-sm" (click)="unblock(client)">
                    Unblock
                  </button>
                } @else {
                  <button type="button" class="btn btn-sm btn-danger" (click)="block(client)">
                    Block
                  </button>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
  styles: `
    app-register-client-form {
      display: block;
      margin-bottom: 20px;
    }
  `,
})
export class ClientsPage implements OnInit {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);
  protected readonly clients = signal<Client[]>([]);

  protected readonly registering = signal(false);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async load(): Promise<void> {
    this.clients.set((await attempt(() => this.#api.clients())) ?? []);
  }

  protected async onRegistered(client: Client): Promise<void> {
    this.registering.set(false);
    this.#toasts.success(`${client.name} registered.`);
    await this.load();
  }

  protected async block(client: Client): Promise<void> {
    const reason = prompt(
      `Why block ${client.name}? Blocked clients cannot place or get orders confirmed.`,
    );
    if (!reason?.trim()) {
      return;
    }
    if (await succeeded(() => this.#api.block(client.id, reason.trim()))) {
      this.#toasts.success(`${client.name} blocked.`);
      await this.load();
    }
  }

  protected async unblock(client: Client): Promise<void> {
    if (await succeeded(() => this.#api.unblock(client.id))) {
      this.#toasts.success(`${client.name} unblocked.`);
      await this.load();
    }
  }
}
