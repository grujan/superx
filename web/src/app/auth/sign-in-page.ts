import { Component, inject, input, isDevMode, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api } from '@/core/api';
import { Auth } from '@/core/auth';
import { SignInResponse } from '@/core/models';
import { Toasts, attempt } from '@/core/toasts';

type Mode = 'sign-in' | 'register';

/** The demo data's accounts, all with the same password. Shown in development builds only. */
const demoAccounts = [
  { email: 'admin@superx.example', label: 'Admin' },
  { email: 'sales@superx.example', label: 'Sales' },
  { email: 'warehouse@superx.example', label: 'Warehouse' },
  { email: 'ana@example.com', label: 'Customer (card)' },
  { email: 'billing@acme.example', label: 'Customer (company)' },
];

@Component({
  selector: 'app-sign-in-page',
  imports: [FormsModule],
  template: `
    <div class="wrap">
      <div class="chips mode">
        <button
          type="button"
          class="chip"
          [class.active]="mode() === 'sign-in'"
          (click)="mode.set('sign-in')"
        >
          Sign in
        </button>
        <button
          type="button"
          class="chip"
          [class.active]="mode() === 'register'"
          (click)="mode.set('register')"
        >
          Create an account
        </button>
      </div>

      <form class="card card-body" (ngSubmit)="submit()">
        @if (mode() === 'register') {
          <p class="muted intro">
            For private customers, paying by card. Companies: ask our sales team.
          </p>
          <label class="field">
            <span>Name</span>
            <input class="input" name="name" required maxlength="200" [(ngModel)]="name" />
          </label>
        }
        <label class="field">
          <span>Email</span>
          <input
            class="input"
            name="email"
            type="email"
            autocomplete="username"
            required
            maxlength="254"
            [(ngModel)]="email"
          />
        </label>
        <label class="field">
          <span>Password</span>
          <input
            class="input"
            name="password"
            type="password"
            [attr.autocomplete]="mode() === 'register' ? 'new-password' : 'current-password'"
            required
            [attr.minlength]="mode() === 'register' ? 8 : null"
            maxlength="128"
            [(ngModel)]="password"
          />
        </label>
        @if (mode() === 'register') {
          <label class="field">
            <span>Street</span>
            <input class="input" name="street" required maxlength="200" [(ngModel)]="street" />
          </label>
          <div class="row">
            <label class="field">
              <span>Postal code</span>
              <input
                class="input"
                name="postalCode"
                required
                maxlength="20"
                [(ngModel)]="postalCode"
              />
            </label>
            <label class="field">
              <span>City</span>
              <input class="input" name="city" required maxlength="100" [(ngModel)]="city" />
            </label>
          </div>
          <label class="field">
            <span>Country</span>
            <input class="input" name="country" required maxlength="100" [(ngModel)]="country" />
          </label>
        }
        <button type="submit" class="btn btn-primary btn-lg" [disabled]="busy()">
          {{ mode() === 'sign-in' ? 'Sign in' : 'Create account' }}
        </button>
      </form>

      @if (showDemoAccounts && mode() === 'sign-in') {
        <div class="card card-body demo">
          <strong>Demo accounts</strong>
          <span class="muted small">Password for all: <span class="mono">Demo123!</span></span>
          <div class="chips">
            @for (account of demoAccounts; track account.email) {
              <button type="button" class="chip" (click)="useDemo(account.email)">
                {{ account.label }}
              </button>
            }
          </div>
        </div>
      }
    </div>
  `,
  styles: `
    .wrap {
      display: grid;
      gap: 16px;
      max-width: 420px;
      margin: 24px auto;
    }
    form {
      display: grid;
      gap: 14px;
    }
    .row {
      display: grid;
      grid-template-columns: 1fr 2fr;
      gap: 12px;
    }
    .intro {
      margin: 0;
    }
    .demo {
      display: grid;
      gap: 8px;
    }
  `,
})
export class SignInPage {
  readonly #api = inject(Api);
  readonly #auth = inject(Auth);
  readonly #router = inject(Router);
  readonly #toasts = inject(Toasts);

  /** Where to go back to, from the query string (set by the guards). */
  readonly returnUrl = input<string>();

  protected readonly showDemoAccounts = isDevMode();
  protected readonly demoAccounts = demoAccounts;
  protected readonly mode = signal<Mode>('sign-in');
  protected readonly busy = signal(false);
  protected readonly name = signal('');
  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly street = signal('');
  protected readonly postalCode = signal('');
  protected readonly city = signal('');
  protected readonly country = signal('Serbia');

  protected useDemo(email: string): void {
    this.email.set(email);
    this.password.set('Demo123!');
  }

  protected async submit(): Promise<void> {
    this.busy.set(true);
    const session = await attempt(() =>
      this.mode() === 'sign-in'
        ? this.#api.signIn(this.email(), this.password())
        : this.#api.register({
            name: this.name(),
            email: this.email(),
            password: this.password(),
            address: {
              street: this.street(),
              city: this.city(),
              postalCode: this.postalCode(),
              country: this.country(),
            },
          }),
    );
    this.busy.set(false);
    if (session) {
      await this.#start(session);
    }
  }

  async #start(session: SignInResponse): Promise<void> {
    this.#auth.start(session);
    this.#toasts.success(`Welcome, ${session.user.name}.`);
    // Only follow app-internal links, never a full URL someone put in the query string.
    const returnUrl = this.returnUrl();
    const target = returnUrl?.startsWith('/') && !returnUrl.startsWith('//') ? returnUrl : null;
    await this.#router.navigateByUrl(target ?? this.#auth.home());
  }
}
