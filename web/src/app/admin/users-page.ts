import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '@/core/api';
import { Auth } from '@/core/auth';
import { Client, Role, User } from '@/core/models';
import { Toasts, attempt } from '@/core/toasts';

const roles: Role[] = ['Admin', 'Sales', 'Warehouse', 'Customer'];

@Component({
  selector: 'app-users-page',
  imports: [FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1>Users</h1>
        <p class="muted">
          Staff accounts, and logins for clients. Private customers can also sign up themselves.
        </p>
      </div>
      <button type="button" class="btn btn-primary" (click)="creating.set(!creating())">
        {{ creating() ? 'Close' : 'New user' }}
      </button>
    </div>

    @if (creating()) {
      <form class="card card-body create" (ngSubmit)="create()">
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
            <span>Password</span>
            <input
              class="input"
              name="password"
              type="password"
              autocomplete="new-password"
              required
              minlength="8"
              maxlength="128"
              [(ngModel)]="password"
            />
          </label>
          <label class="field">
            <span>Role</span>
            <select class="input" name="role" [(ngModel)]="role">
              @for (option of roles; track option) {
                <option [value]="option">{{ option }}</option>
              }
            </select>
          </label>
          @if (role() === 'Customer') {
            <label class="field">
              <span>Shops for client</span>
              <select class="input" name="clientId" required [(ngModel)]="clientId">
                @for (client of clients(); track client.id) {
                  <option [value]="client.id">{{ client.name }}</option>
                }
              </select>
            </label>
          }
          <button type="submit" class="btn btn-primary" [disabled]="saving()">Create</button>
        </div>
      </form>
    }

    <div class="card table-wrap">
      <table class="table">
        <thead>
          <tr>
            <th>Name</th>
            <th>Email</th>
            <th>Role</th>
            <th>Client</th>
            <th>Permissions</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          @for (user of users(); track user.id) {
            <tr [class.inactive]="!user.isActive">
              <td>{{ user.name }}</td>
              <td>{{ user.email }}</td>
              <td>
                <span class="badge">{{ user.role }}</span>
              </td>
              <td>{{ clientName(user.clientId) }}</td>
              <td class="small muted">{{ user.permissions.join(', ') }}</td>
              <td class="actions">
                @if (user.isActive) {
                  <button
                    type="button"
                    class="btn btn-sm btn-danger"
                    [disabled]="user.id === auth.user()?.id"
                    (click)="setActive(user, false)"
                  >
                    Deactivate
                  </button>
                } @else {
                  <button type="button" class="btn btn-sm" (click)="setActive(user, true)">
                    Activate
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
    .create {
      margin-bottom: 16px;
    }
    tr.inactive td {
      opacity: 0.5;
    }
  `,
})
export class UsersPage implements OnInit {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);
  protected readonly auth = inject(Auth);

  protected readonly roles = roles;
  protected readonly users = signal<User[]>([]);
  protected readonly clients = signal<Client[]>([]);
  protected readonly creating = signal(false);
  protected readonly saving = signal(false);
  protected readonly name = signal('');
  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly role = signal<Role>('Sales');
  protected readonly clientId = signal<string | null>(null);

  readonly #clientNames = computed(() => new Map(this.clients().map((c) => [c.id, c.name])));

  async ngOnInit(): Promise<void> {
    const [users, clients] = await Promise.all([
      attempt(() => this.#api.users()),
      attempt(() => this.#api.clients()),
    ]);
    this.users.set(users ?? []);
    this.clients.set(clients ?? []);
  }

  protected clientName(id: string | null): string {
    return id ? (this.#clientNames().get(id) ?? '') : '';
  }

  protected async create(): Promise<void> {
    this.saving.set(true);
    const user = await attempt(() =>
      this.#api.createUser({
        name: this.name(),
        email: this.email(),
        password: this.password(),
        role: this.role(),
        clientId: this.role() === 'Customer' ? this.clientId() : null,
      }),
    );
    this.saving.set(false);
    if (user) {
      this.#toasts.success(`${user.name} can now sign in.`);
      this.creating.set(false);
      this.name.set('');
      this.email.set('');
      this.password.set('');
      this.users.update((users) => [...users, user]);
    }
  }

  protected async setActive(user: User, active: boolean): Promise<void> {
    const updated = await attempt(() => this.#api.setUserActive(user.id, active));
    if (updated) {
      this.#toasts.success(`${updated.name} ${active ? 'activated' : 'deactivated'}.`);
      this.users.update((users) => users.map((u) => (u.id === updated.id ? updated : u)));
    }
  }
}
