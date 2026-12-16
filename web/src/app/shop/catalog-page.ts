import { CurrencyPipe } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from '@/core/api';
import { Article, Category, Paged } from '@/core/models';
import { Auth } from '@/core/auth';
import { ShoppingCart } from '@/core/cart';
import { Toasts, attempt } from '@/core/toasts';
import { Pager } from '@/shared/pager';

const searchDebounceMs = 300;
const pageSize = 12;

@Component({
  selector: 'app-catalog-page',
  imports: [CurrencyPipe, Pager],
  template: `
    <div class="page-header">
      <div>
        <h1>Catalog</h1>
        <p class="muted">Prices exclude VAT; it is added on the order.</p>
      </div>
      <input
        class="input search"
        type="search"
        placeholder="Search by name or SKU…"
        aria-label="Search articles"
        [value]="searchDraft()"
        (input)="onSearchInput($event)"
        (keydown.enter)="commitSearch()"
      />
    </div>

    <div class="chips toolbar">
      <button
        type="button"
        class="chip"
        [class.active]="!categoryId()"
        (click)="selectCategory(null)"
      >
        All
      </button>
      @for (category of categories(); track category.id) {
        <button
          type="button"
          class="chip"
          [class.active]="category.id === categoryId()"
          (click)="selectCategory(category.id)"
        >
          {{ category.name }}
        </button>
      }
    </div>

    @if (result(); as result) {
      @if (result.items.length) {
        <div class="product-grid">
          @for (article of result.items; track article.id) {
            <article class="card product">
              <div class="product-head">
                <span class="muted small">{{ categoryName(article.categoryId) }}</span>
                <span class="mono muted">{{ article.sku }}</span>
              </div>
              <h2>{{ article.name }}</h2>
              <p class="muted description">{{ article.description }}</p>
              <div class="product-foot">
                <div>
                  <div class="price">{{ article.price | currency: 'EUR' }}</div>
                  <div class="muted small">
                    {{ article.priceWithVat | currency: 'EUR' }} incl. VAT
                  </div>
                  @if (article.available > 0) {
                    <span class="small stock">{{ article.available }} in stock</span>
                  } @else {
                    <span class="small sold-out">Sold out</span>
                  }
                </div>
                <button
                  type="button"
                  class="btn btn-primary"
                  [disabled]="article.available === 0 || auth.isStaff()"
                  (click)="addToCart(article)"
                >
                  Add to cart
                </button>
              </div>
            </article>
          }
        </div>
        <app-pager
          [page]="result.page"
          [totalPages]="result.totalPages"
          (pageChange)="page.set($event); load()"
        />
      } @else {
        <div class="card empty">No articles match your search.</div>
      }
    }
  `,
  styles: `
    .search {
      width: min(320px, 100%);
    }
    .product-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
      gap: 16px;
    }
    .product {
      display: flex;
      flex-direction: column;
      gap: 8px;
      padding: 18px;
    }
    .product-head {
      display: flex;
      justify-content: space-between;
    }
    .description {
      flex: 1;
      margin: 0;
      font-size: 13px;
    }
    .product-foot {
      display: flex;
      align-items: flex-end;
      justify-content: space-between;
      gap: 12px;
      margin-top: 8px;
    }
    .price {
      font-size: 18px;
      font-weight: 700;
    }
    .stock {
      color: var(--ok);
    }
    .sold-out {
      color: var(--danger);
    }
  `,
})
export class CatalogPage implements OnInit, OnDestroy {
  readonly #api = inject(Api);
  readonly #toasts = inject(Toasts);
  protected readonly auth = inject(Auth);
  readonly #cart = inject(ShoppingCart);
  readonly #router = inject(Router);

  protected readonly categories = signal<Category[]>([]);
  protected readonly result = signal<Paged<Article> | null>(null);
  protected readonly searchDraft = signal('');
  protected readonly categoryId = signal<string | null>(null);
  protected readonly page = signal(1);

  readonly #categoryNames = computed(() => new Map(this.categories().map((c) => [c.id, c.name])));
  #search = '';
  #debounce?: ReturnType<typeof setTimeout>;
  #latestRequest = 0;

  async ngOnInit(): Promise<void> {
    void this.load();
    this.categories.set((await attempt(() => this.#api.categories())) ?? []);
  }

  ngOnDestroy(): void {
    clearTimeout(this.#debounce);
  }

  protected categoryName(id: string): string {
    return this.#categoryNames().get(id) ?? '';
  }

  protected onSearchInput(event: Event): void {
    this.searchDraft.set((event.target as HTMLInputElement).value);
    clearTimeout(this.#debounce);
    this.#debounce = setTimeout(() => this.commitSearch(), searchDebounceMs);
  }

  protected commitSearch(): void {
    clearTimeout(this.#debounce);
    if (this.searchDraft().trim() === this.#search) {
      return;
    }
    this.#search = this.searchDraft().trim();
    this.page.set(1);
    void this.load();
  }

  protected selectCategory(categoryId: string | null): void {
    this.categoryId.set(categoryId);
    this.page.set(1);
    void this.load();
  }

  protected async load(): Promise<void> {
    // Typing fast fires overlapping requests; only the newest one may update the page.
    const request = ++this.#latestRequest;
    const result = await attempt(() =>
      this.#api.articles({
        search: this.#search,
        categoryId: this.categoryId(),
        page: this.page(),
        pageSize,
      }),
    );
    if (result && request === this.#latestRequest) {
      this.result.set(result);
    }
  }

  /** Anyone may browse; buying needs a customer account, so guests are asked to sign in first. */
  protected async addToCart(article: Article): Promise<void> {
    if (!this.auth.user()) {
      this.#toasts.success('Sign in or create an account to start shopping.');
      await this.#router.navigate(['/sign-in'], { queryParams: { returnUrl: '/shop' } });
      return;
    }
    const cart = await attempt(() => this.#api.addToCart(article.id, 1));
    if (cart) {
      this.#cart.set(cart);
      this.#toasts.success(`${article.name} added to the cart.`);
    }
  }
}
