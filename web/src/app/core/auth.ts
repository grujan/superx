import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Permission, SignInResponse, User } from '@/core/models';
import { Toasts } from '@/core/toasts';

const storageKey = 'superx.session';

/**
 * The signed-in user and their access token. The token lives in sessionStorage: it survives a
 * reload but not closing the tab. What the user may do comes from the API (`permissions`); the
 * UI only uses it to hide what would be refused anyway. The API checks every request itself.
 */
@Injectable({ providedIn: 'root' })
export class Auth {
  readonly #router = inject(Router);
  readonly #session = signal<SignInResponse | null>(readStoredSession());

  readonly user = computed<User | null>(() => this.#session()?.user ?? null);
  readonly token = computed(() => this.#session()?.accessToken ?? null);
  readonly isCustomer = computed(() => this.user()?.role === 'Customer');
  readonly isStaff = computed(() => !!this.user() && !this.isCustomer());

  can(permission: Permission): boolean {
    return this.user()?.permissions.includes(permission) ?? false;
  }

  start(session: SignInResponse): void {
    this.#session.set(session);
    store(session);
  }

  signOut(returnUrl?: string): void {
    this.#session.set(null);
    store(null);
    void this.#router.navigate(['/sign-in'], { queryParams: returnUrl ? { returnUrl } : {} });
  }

  /** Where to go after signing in: customers shop, staff start at their first back-office page. */
  home(): string {
    if (!this.isStaff()) {
      return '/shop';
    }
    return backOffice.find((page) => this.can(page.permission))?.path ?? '/shop';
  }
}

/** Back-office pages and what they need, in menu order. */
export const backOffice: { path: string; label: string; permission: Permission }[] = [
  { path: '/admin/orders', label: 'Orders', permission: 'orders.view' },
  { path: '/admin/invoices', label: 'Invoices', permission: 'billing.manage' },
  { path: '/admin/stock', label: 'Stock', permission: 'stock.manage' },
  { path: '/admin/clients', label: 'Clients', permission: 'clients.manage' },
  { path: '/admin/articles', label: 'Articles', permission: 'catalog.manage' },
  { path: '/admin/users', label: 'Users', permission: 'users.manage' },
];

/**
 * Sends the token with every API call. A 401 on a call other than signing in means the token
 * expired or the account was disabled: sign out and ask to sign in again.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(Auth);
  const toasts = inject(Toasts);
  const router = inject(Router);
  const token = auth.token();
  const authorized =
    token && request.url.startsWith('/api/')
      ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
      : request;

  return next(authorized).pipe(
    catchError((error: HttpErrorResponse) => {
      // Several calls can fail at once; only the first one signs out.
      if (error.status === 401 && !isSignIn(request.url) && auth.user()) {
        toasts.error('Please sign in again.');
        auth.signOut(router.url);
      }
      return throwError(() => error);
    }),
  );
};

function isSignIn(url: string): boolean {
  return url.startsWith('/api/auth/');
}

/** Only for signed-in customers. Others are sent to sign in, or to their own start page. */
export const customerGuard: CanActivateFn = (_route, state) =>
  allow(state.url, (auth) => auth.isCustomer());

/** Only for staff with the given permission. */
export function permissionGuard(permission: Permission): CanActivateFn {
  return (_route, state) => allow(state.url, (auth) => auth.can(permission));
}

function allow(url: string, check: (auth: Auth) => boolean): boolean | UrlTree {
  const auth = inject(Auth);
  const router = inject(Router);
  if (!auth.user()) {
    return router.createUrlTree(['/sign-in'], { queryParams: { returnUrl: url } });
  }
  return check(auth) || router.parseUrl(auth.home());
}

function readStoredSession(): SignInResponse | null {
  try {
    const session = JSON.parse(
      sessionStorage.getItem(storageKey) ?? 'null',
    ) as SignInResponse | null;
    return session && new Date(session.expiresAt) > new Date() ? session : null;
  } catch {
    return null;
  }
}

function store(session: SignInResponse | null): void {
  try {
    if (session) {
      sessionStorage.setItem(storageKey, JSON.stringify(session));
    } else {
      sessionStorage.removeItem(storageKey);
    }
  } catch {
    // Storage can be unavailable (private mode); the session just won't survive a reload.
  }
}
