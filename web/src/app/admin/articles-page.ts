import { PercentPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Api } from '@/core/api';
import { Article, Category, Paged } from '@/core/models';
import { Toasts, attempt, succeeded } from '@/core/toasts';
import { CreateArticleForm } from '@/admin/create-article-form';
import { Pager } from '@/shared/pager';
import { StatusBadge } from '@/shared/status-badge';

@Component({
  selector: 'app-articles-page',
  imports: [CreateArticleForm, Pager, PercentPipe, StatusBadge],
  template: `
    <div class="page-header">
      <div>
        <h1>Articles</h1>
        <p class="muted">A price change applies to new orders; placed orders keep their price.</p>
      </div>
      <div class="toolbar">
        <label class="check">
          <input type="checkbox" [checked]="includeInactive()" (change)="toggleInactive()" />
          Show inactive
        </label>
        <button type="button" class="btn btn-primary" (click)="creating.set(!creating())">
          {{ creating() ? 'Close' : 'New article' }}
        </button>
      </div>
    </div>

    @if (creating()) {
      <app-create-article-form [categories]="categories()" (created)="onCreated($event)" />
    }

    @if (result(); as result) {
      <div class="card table-wrap">
        <table class="table">
          <thead>
            <tr>
              <th>Article</th>
              <th>Category</th>
              <th class="num">VAT</th>
              <th class="num">Available</th>
              <th class="num">Price (net)</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            @for (article of result.items; track article.id) {
              <tr>
                <td>
                  <div>
                    {{ article.name }}
                    @if (!article.isActive) {
                      <app-status-badge status="Inactive" />
                    }
                  </div>
                  <div class="mono muted">{{ article.sku }}</div>
                </td>
                <td>{{ categoryName(article.categoryId) }}</td>
                <td class="num">{{ article.vatRate | percent }}</td>
                <td class="num">{{ article.available }}</td>
                <td class="num">
                  <form
                    class="actions"
                    (submit)="changePrice(article, price); $event.preventDefault()"
                  >
                    <input
                      #price
                      class="input price"
                      type="number"
                      min="0.01"
                      step="0.01"
                      [value]="article.price"
                      [attr.aria-label]="'Price of ' + article.name"
                    />
                    <button type="submit" class="btn btn-sm">Save</button>
                  </form>
                </td>
                <td class="actions">
                  <button
                    type="button"
                    class="btn btn-sm"
                    [class.btn-danger]="article.isActive"
                    (click)="setActive(article, !article.isActive)"
                  >
                    {{ article.isActive ? 'Deactivate' : 'Activate' }}
                  </button>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <app-pager
        [page]="result.page"
        [totalPages]="result.totalPages"
        (pageChange)="load($event)"
      />
    }
  `,
  styles: `
    .price {
      width: 100px;
      height: 28px;
      text-align: right;
    }
    app-create-article-form {
      display: block;
      margin-bottom: 20px;
    }
  `,
})
export class ArticlesPage implements OnInit {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);

  protected readonly categories = signal<Category[]>([]);
  protected readonly result = signal<Paged<Article> | null>(null);
  protected readonly includeInactive = signal(true);
  protected readonly creating = signal(false);

  readonly #categoryNames = computed(() => new Map(this.categories().map((c) => [c.id, c.name])));

  async ngOnInit(): Promise<void> {
    void this.load(1);
    this.categories.set((await attempt(() => this.#api.categories())) ?? []);
  }

  protected categoryName(id: string): string {
    return this.#categoryNames().get(id) ?? '';
  }

  protected toggleInactive(): void {
    this.includeInactive.update((value) => !value);
    void this.load(1);
  }

  protected async load(page = this.result()?.page ?? 1): Promise<void> {
    const result = await attempt(() =>
      this.#api.articles({ includeInactive: this.includeInactive(), page, pageSize: 20 }),
    );
    if (result) {
      this.result.set(result);
    }
  }

  protected async onCreated(article: Article): Promise<void> {
    this.creating.set(false);
    this.#toasts.success(`${article.sku} created. Restock it on the Stock page to sell it.`);
    await this.load();
  }

  protected async changePrice(article: Article, input: HTMLInputElement): Promise<void> {
    const price = input.valueAsNumber;
    if (price === article.price) {
      return;
    }
    if (await succeeded(() => this.#api.changePrice(article.id, price))) {
      this.#toasts.success(`${article.sku} now costs ${price.toFixed(2)} EUR.`);
      await this.load();
    } else {
      input.value = String(article.price);
    }
  }

  protected async setActive(article: Article, active: boolean): Promise<void> {
    if (await succeeded(() => this.#api.setActive(article.id, active))) {
      this.#toasts.success(`${article.sku} ${active ? 'activated' : 'deactivated'}.`);
      await this.load();
    }
  }
}
