import { Component, computed, input } from '@angular/core';

const tones: Record<string, string> = {
  Pending: 'warn',
  Confirmed: 'info',
  Shipped: 'ok',
  Issued: 'info',
  PartiallyPaid: 'warn',
  Paid: 'ok',
  Overdue: 'danger',
  Blocked: 'danger',
  Low: 'danger',
  Inactive: 'muted',
};

/** Colored pill for a status such as an order's or an invoice's. */
@Component({
  selector: 'app-status-badge',
  template: `<span class="badge" [attr.data-tone]="tone()">{{ label() }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();

  protected readonly label = computed(() => this.status().replaceAll(/([a-z])([A-Z])/g, '$1 $2'));
  protected readonly tone = computed(() => tones[this.status()] ?? 'muted');
}
