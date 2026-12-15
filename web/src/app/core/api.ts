import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import {
  Article,
  Cart,
  Category,
  Client,
  ConfirmOrderResult,
  CreateArticle,
  CreditNote,
  CreditNoteRequest,
  Invoice,
  InvoiceStatus,
  Order,
  OrderStatus,
  Paged,
  RegisterClient,
  Stock,
} from '@/core/models';

type Params = Record<string, string | number | boolean | null | undefined>;

/** Typed client for the SuperX REST API. Every method returns a promise. */
@Injectable({ providedIn: 'root' })
export class Api {
  readonly #http = inject(HttpClient);

  categories = () => this.#get<Category[]>('/api/categories');
  articles = (query: {
    search?: string;
    categoryId?: string | null;
    includeInactive?: boolean;
    page?: number;
    pageSize?: number;
  }) => this.#get<Paged<Article>>('/api/articles', query);
  createArticle = (body: CreateArticle) => this.#post<Article>('/api/articles', body);
  changePrice = (id: string, price: number) =>
    this.#send(this.#http.put<void>(`/api/articles/${id}/price`, { price }));
  setActive = (id: string, active: boolean) =>
    this.#post<void>(`/api/articles/${id}/${active ? 'activate' : 'deactivate'}`);

  clients = () => this.#get<Client[]>('/api/clients');
  registerIndividual = (body: RegisterClient) =>
    this.#post<Client>('/api/clients/individuals', body);
  registerCompany = (body: RegisterClient) => this.#post<Client>('/api/clients/companies', body);
  block = (id: string, reason: string) => this.#post<void>(`/api/clients/${id}/block`, { reason });
  unblock = (id: string) => this.#post<void>(`/api/clients/${id}/unblock`);

  cart = (clientId: string) => this.#get<Cart>(`/api/clients/${clientId}/cart`);
  addToCart = (clientId: string, articleId: string, quantity: number) =>
    this.#post<Cart>(`/api/clients/${clientId}/cart/items`, { articleId, quantity });
  changeCartQuantity = (clientId: string, articleId: string, quantity: number) =>
    this.#send(
      this.#http.put<Cart>(`/api/clients/${clientId}/cart/items/${articleId}`, { quantity }),
    );
  removeFromCart = (clientId: string, articleId: string) =>
    this.#send(this.#http.delete<Cart>(`/api/clients/${clientId}/cart/items/${articleId}`));
  checkout = (clientId: string) => this.#post<Order>(`/api/clients/${clientId}/cart/checkout`);

  orders = (query: {
    status?: OrderStatus | null;
    clientId?: string | null;
    page?: number;
    pageSize?: number;
  }) => this.#get<Paged<Order>>('/api/orders', query);
  confirmOrder = (id: string) => this.#post<ConfirmOrderResult>(`/api/orders/${id}/confirm`);
  shipOrder = (id: string) => this.#post<void>(`/api/orders/${id}/ship`);
  cancelOrder = (id: string, reason: string) =>
    this.#post<CreditNote | null>(`/api/orders/${id}/cancel`, { reason });

  stock = (lowOnly = false) => this.#get<Stock[]>('/api/stock', { lowOnly });
  restock = (articleId: string, quantity: number, reference: string) =>
    this.#post<Stock>(`/api/stock/${articleId}/restock`, { quantity, reference });

  invoices = (query: {
    clientId?: string | null;
    status?: InvoiceStatus | null;
    overdueOnly?: boolean;
    page?: number;
    pageSize?: number;
  }) => this.#get<Paged<Invoice>>('/api/invoices', query);
  registerPayment = (id: string, amount: number, reference: string) =>
    this.#post<Invoice>(`/api/invoices/${id}/payments`, { amount, reference });
  issueCreditNote = (id: string, body: CreditNoteRequest) =>
    this.#post<CreditNote>(`/api/invoices/${id}/credit-notes`, body);
  sendOverdueReminders = () => this.#post<{ sent: number }>('/api/invoices/overdue-reminders');
  creditNotes = (query: { invoiceId?: string; clientId?: string }) =>
    this.#get<CreditNote[]>('/api/credit-notes', query);

  #get<T>(url: string, params?: Params): Promise<T> {
    return this.#send(this.#http.get<T>(url, { params: clean(params) }));
  }

  #post<T>(url: string, body: unknown = null): Promise<T> {
    return this.#send(this.#http.post<T>(url, body));
  }

  #send<T>(request: Observable<T>): Promise<T> {
    return firstValueFrom(request);
  }
}

/** Drops empty values so they don't end up as `?search=&status=null` in the URL. */
function clean(params?: Params): Record<string, string | number | boolean> {
  const result: Record<string, string | number | boolean> = {};
  for (const [key, value] of Object.entries(params ?? {})) {
    if (value !== null && value !== undefined && value !== '') {
      result[key] = value;
    }
  }
  return result;
}
