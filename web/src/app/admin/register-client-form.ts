import { Component, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '@/core/api';
import { Client, RegisterClient } from '@/core/models';
import { attempt } from '@/core/toasts';

type ClientKind = 'individual' | 'company';

@Component({
  selector: 'app-register-client-form',
  imports: [FormsModule],
  template: `
    <form class="card card-body" (ngSubmit)="submit()">
      <div class="chips kind">
        <button
          type="button"
          class="chip"
          [class.active]="kind() === 'individual'"
          (click)="kind.set('individual')"
        >
          Individual (card)
        </button>
        <button
          type="button"
          class="chip"
          [class.active]="kind() === 'company'"
          (click)="kind.set('company')"
        >
          Company (invoice)
        </button>
      </div>

      <div class="form-grid">
        <label class="field">
          <span>Name</span>
          <input class="input" name="name" required maxlength="200" [(ngModel)]="name" />
        </label>
        <label class="field">
          <span>Email</span>
          <input
            class="input"
            name="email"
            type="email"
            required
            maxlength="254"
            [(ngModel)]="email"
          />
        </label>
        <label class="field">
          <span>Street</span>
          <input class="input" name="street" required maxlength="200" [(ngModel)]="street" />
        </label>
        <label class="field">
          <span>City</span>
          <input class="input" name="city" required maxlength="100" [(ngModel)]="city" />
        </label>
        <label class="field">
          <span>Postal code</span>
          <input class="input" name="postalCode" required maxlength="20" [(ngModel)]="postalCode" />
        </label>
        <label class="field">
          <span>Country</span>
          <input class="input" name="country" required maxlength="100" [(ngModel)]="country" />
        </label>
        @if (kind() === 'company') {
          <label class="field">
            <span>VAT number</span>
            <input class="input" name="vatNumber" required maxlength="20" [(ngModel)]="vatNumber" />
          </label>
          <label class="field">
            <span>Payment terms (days)</span>
            <input
              class="input"
              name="terms"
              type="number"
              min="1"
              max="90"
              [(ngModel)]="paymentTermDays"
            />
          </label>
          <label class="field">
            <span>Credit limit (EUR)</span>
            <input
              class="input"
              name="creditLimit"
              type="number"
              min="1"
              [(ngModel)]="creditLimit"
            />
          </label>
        }
        <button type="submit" class="btn btn-primary" [disabled]="saving()">Register</button>
      </div>
    </form>
  `,
  styles: `
    .kind {
      margin-bottom: 16px;
    }
  `,
})
export class RegisterClientForm {
  readonly #api = inject(Api);

  readonly registered = output<Client>();

  protected readonly kind = signal<ClientKind>('individual');
  protected readonly saving = signal(false);
  protected readonly name = signal('');
  protected readonly email = signal('');
  protected readonly street = signal('');
  protected readonly city = signal('');
  protected readonly postalCode = signal('');
  protected readonly country = signal('Serbia');
  protected readonly vatNumber = signal('');
  protected readonly paymentTermDays = signal(30);
  protected readonly creditLimit = signal(5000);

  protected async submit(): Promise<void> {
    const request: RegisterClient = {
      name: this.name(),
      email: this.email(),
      address: {
        street: this.street(),
        city: this.city(),
        postalCode: this.postalCode(),
        country: this.country(),
      },
    };
    const isCompany = this.kind() === 'company';
    if (isCompany) {
      request.vatNumber = this.vatNumber();
      request.paymentTermDays = this.paymentTermDays();
      request.creditLimit = this.creditLimit();
    }

    this.saving.set(true);
    const client = await attempt(() =>
      isCompany ? this.#api.registerCompany(request) : this.#api.registerIndividual(request),
    );
    this.saving.set(false);
    if (client) {
      this.registered.emit(client);
    }
  }
}
