import { Component, inject, input, linkedSignal, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '@/core/api';
import { Article, Category } from '@/core/models';
import { attempt } from '@/core/toasts';

const vatRates = [
  { value: 0.2, label: 'Standard 20%' },
  { value: 0.1, label: 'Reduced 10%' },
  { value: 0, label: 'Exempt 0%' },
];

@Component({
  selector: 'app-create-article-form',
  imports: [FormsModule],
  template: `
    <form class="card card-body form-grid" (ngSubmit)="submit()">
      <label class="field">
        <span>SKU</span>
        <input
          class="input mono"
          name="sku"
          required
          minlength="3"
          maxlength="32"
          [(ngModel)]="sku"
        />
      </label>
      <label class="field">
        <span>Name</span>
        <input class="input" name="name" required maxlength="200" [(ngModel)]="name" />
      </label>
      <label class="field">
        <span>Category</span>
        <select class="input" name="category" [(ngModel)]="categoryId">
          @for (category of categories(); track category.id) {
            <option [ngValue]="category.id">{{ category.name }}</option>
          }
        </select>
      </label>
      <label class="field">
        <span>Price (net, EUR)</span>
        <input
          class="input"
          name="price"
          type="number"
          min="0.01"
          step="0.01"
          [(ngModel)]="price"
        />
      </label>
      <label class="field">
        <span>VAT</span>
        <select class="input" name="vat" [(ngModel)]="vatRate">
          @for (rate of vatRates; track rate.value) {
            <option [ngValue]="rate.value">{{ rate.label }}</option>
          }
        </select>
      </label>
      <label class="field">
        <span>Reorder at</span>
        <input class="input" name="reorderLevel" type="number" min="0" [(ngModel)]="reorderLevel" />
      </label>
      <label class="field description">
        <span>Description</span>
        <input class="input" name="description" maxlength="2000" [(ngModel)]="description" />
      </label>
      <button type="submit" class="btn btn-primary" [disabled]="saving()">Create</button>
    </form>
  `,
  styles: `
    .description {
      grid-column: span 2;
    }
  `,
})
export class CreateArticleForm {
  readonly #api = inject(Api);

  readonly categories = input.required<Category[]>();
  readonly created = output<Article>();

  protected readonly vatRates = vatRates;
  protected readonly saving = signal(false);
  protected readonly sku = signal('');
  protected readonly name = signal('');
  protected readonly categoryId = linkedSignal(() => this.categories()[0]?.id ?? '');
  protected readonly price = signal(10);
  protected readonly vatRate = signal(0.2);
  protected readonly reorderLevel = signal(5);
  protected readonly description = signal('');

  protected async submit(): Promise<void> {
    this.saving.set(true);
    const article = await attempt(() =>
      this.#api.createArticle({
        sku: this.sku(),
        name: this.name(),
        categoryId: this.categoryId(),
        price: this.price(),
        vatRate: this.vatRate(),
        reorderLevel: this.reorderLevel(),
        description: this.description() || null,
      }),
    );
    this.saving.set(false);
    if (article) {
      this.created.emit(article);
    }
  }
}
