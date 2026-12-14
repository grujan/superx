import { Component, inject } from '@angular/core';
import { Toasts } from '@/core/toasts';

@Component({
  selector: 'app-toast-host',
  template: `
    <div class="toasts" aria-live="polite">
      @for (toast of toasts.items(); track toast.id) {
        <button
          type="button"
          class="toast"
          [class.error]="toast.kind === 'error'"
          (click)="toasts.dismiss(toast.id)"
        >
          <span class="icon" aria-hidden="true">{{ toast.kind === 'error' ? '!' : '✓' }}</span>
          <span>{{ toast.text }}</span>
        </button>
      }
    </div>
  `,
  styles: `
    .toasts {
      position: fixed;
      right: 20px;
      bottom: 20px;
      z-index: 100;
      display: flex;
      flex-direction: column;
      gap: 8px;
      max-width: min(420px, calc(100vw - 40px));
    }
    .toast {
      display: flex;
      gap: 10px;
      align-items: flex-start;
      padding: 12px 14px;
      border: 0;
      border-radius: 10px;
      background: #111827;
      color: #fff;
      font: inherit;
      text-align: left;
      box-shadow: 0 8px 24px rgb(0 0 0 / 18%);
      cursor: pointer;
      animation: slide-in 0.2s ease-out;
    }
    .toast.error {
      background: #7f1d1d;
    }
    .icon {
      display: grid;
      place-items: center;
      flex: none;
      width: 20px;
      height: 20px;
      border-radius: 50%;
      background: rgb(255 255 255 / 18%);
      font-size: 12px;
      font-weight: 700;
    }
    @keyframes slide-in {
      from {
        transform: translateY(8px);
        opacity: 0;
      }
    }
  `,
})
export class ToastHost {
  protected readonly toasts = inject(Toasts);
}
