import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { Problem } from '@/core/models';

export interface Toast {
  id: number;
  kind: 'success' | 'error';
  text: string;
}

/** Short-lived messages in the corner of the screen. */
@Injectable({ providedIn: 'root' })
export class Toasts {
  readonly items = signal<Toast[]>([]);
  #nextId = 1;

  success(text: string): void {
    this.#show('success', text);
  }

  error(text: string): void {
    this.#show('error', text);
  }

  dismiss(id: number): void {
    this.items.update((items) => items.filter((t) => t.id !== id));
  }

  #show(kind: Toast['kind'], text: string): void {
    const id = this.#nextId++;
    this.items.update((items) => [...items, { id, kind, text }]);
    setTimeout(() => this.dismiss(id), kind === 'error' ? 7000 : 4000);
  }
}

/**
 * Shows every failed API call as an error toast, using the problem details the API returns.
 * Pages therefore don't need their own error messages; they just stop what they were doing.
 * An expired session (401 outside sign-in) is left to the auth interceptor.
 */
export const problemInterceptor: HttpInterceptorFn = (request, next) => {
  const toasts = inject(Toasts);
  return next(request).pipe(
    catchError((error: HttpErrorResponse) => {
      const sessionExpired = error.status === 401 && !request.url.startsWith('/api/auth/');
      if (!sessionExpired) {
        toasts.error(describe(error));
      }
      return throwError(() => error);
    }),
  );
};

function describe(error: HttpErrorResponse): string {
  if (error.status === 0) {
    return 'Cannot reach the API. Is it running on http://localhost:5080?';
  }

  const problem = error.error as Problem | null;
  if (problem?.errors) {
    return Object.values(problem.errors).flat().join(' ');
  }
  return problem?.detail ?? problem?.title ?? error.message;
}

/** Runs an API call; on failure returns undefined (the interceptor already told the user). */
export async function attempt<T>(action: () => Promise<T>): Promise<T | undefined> {
  try {
    return await action();
  } catch {
    return undefined;
  }
}

/** For calls without a result: tells whether the call succeeded. */
export async function succeeded(action: () => Promise<unknown>): Promise<boolean> {
  try {
    await action();
    return true;
  } catch {
    return false;
  }
}
