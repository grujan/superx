// TypeScript mirrors of the API's DTOs (SuperX.Application.Contracts).

export type OrderStatus = 'Pending' | 'Confirmed' | 'Shipped' | 'Cancelled';
export type InvoiceStatus = 'Issued' | 'PartiallyPaid' | 'Paid' | 'Credited';
export type PaymentMethod = 'Card' | 'BankTransfer';

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface Category {
  id: string;
  name: string;
}

export interface Article {
  id: string;
  sku: string;
  name: string;
  description: string;
  price: number;
  priceWithVat: number;
  vatRate: number;
  categoryId: string;
  isActive: boolean;
  available: number;
}

export interface Address {
  street: string;
  city: string;
  postalCode: string;
  country: string;
}

export interface Client {
  id: string;
  name: string;
  email: string;
  billingAddress: Address;
  vatNumber: string | null;
  paymentMethod: PaymentMethod;
  paymentTermDays: number;
  creditLimit: number;
  isBlocked: boolean;
  blockReason: string | null;
}

export interface CartLine {
  articleId: string;
  sku: string;
  name: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

export interface Cart {
  lines: CartLine[];
  total: number;
}

export interface OrderLine {
  articleId: string;
  sku: string;
  name: string;
  quantity: number;
  unitPrice: number;
  vatRate: number;
  lineTotal: number;
}

export interface Order {
  id: string;
  number: string;
  clientId: string;
  clientName: string;
  status: OrderStatus;
  placedAt: string;
  confirmedAt: string | null;
  shippedAt: string | null;
  cancelledAt: string | null;
  cancellationReason: string | null;
  net: number;
  vat: number;
  total: number;
  lines: OrderLine[];
}

export interface ConfirmOrderResult {
  orderNumber: string;
  invoiceId: string;
  invoiceNumber: string;
  invoiceStatus: InvoiceStatus;
  amountDue: number;
  dueDate: string;
}

export interface InvoiceLine {
  id: string;
  sku: string;
  name: string;
  quantity: number;
  creditedQuantity: number;
  unitPrice: number;
  vatRate: number;
  lineTotal: number;
}

export interface Payment {
  amount: number;
  method: PaymentMethod;
  reference: string;
  receivedAt: string;
  isRefund: boolean;
}

export interface Invoice {
  id: string;
  number: string;
  orderId: string;
  orderNumber: string;
  clientId: string;
  clientName: string;
  paymentMethod: PaymentMethod;
  status: InvoiceStatus;
  issuedAt: string;
  dueDate: string;
  isOverdue: boolean;
  net: number;
  vat: number;
  total: number;
  paid: number;
  credited: number;
  amountDue: number;
  refundDue: number;
  lines: InvoiceLine[];
  payments: Payment[];
}

export interface CreditNote {
  id: string;
  number: string;
  invoiceId: string;
  invoiceNumber: string;
  clientId: string;
  reason: string;
  issuedAt: string;
  total: number;
}

export interface Stock {
  articleId: string;
  sku: string;
  onHand: number;
  reserved: number;
  available: number;
  reorderLevel: number;
  isLow: boolean;
}

/** RFC 7807 problem details returned by the API for every error. */
export interface Problem {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

export interface CreateArticle {
  sku: string;
  name: string;
  price: number;
  vatRate: number;
  categoryId: string;
  reorderLevel: number;
  description: string | null;
}

export interface RegisterClient {
  name: string;
  email: string;
  address: Address;
  vatNumber?: string;
  paymentTermDays?: number;
  creditLimit?: number;
}

export interface CreditNoteRequest {
  lines: { invoiceLineId: string; quantity: number }[];
  reason: string;
  returnToStock: boolean;
}

export type Role = 'Customer' | 'Sales' | 'Warehouse' | 'Admin';

/** Mirrors SuperX.Application.Users.Permission. */
export type Permission =
  | 'catalog.manage'
  | 'clients.manage'
  | 'orders.view'
  | 'orders.process'
  | 'orders.ship'
  | 'stock.manage'
  | 'billing.manage'
  | 'users.manage';

export interface User {
  id: string;
  email: string;
  name: string;
  role: Role;
  clientId: string | null;
  isActive: boolean;
  permissions: Permission[];
}

export interface Profile {
  user: User;
  client: Client | null;
}

export interface SignInResponse {
  accessToken: string;
  expiresAt: string;
  user: User;
}

export interface RegisterCustomer {
  name: string;
  email: string;
  password: string;
  address: Address;
}

export interface CreateUser {
  name: string;
  email: string;
  password: string;
  role: Role;
  clientId: string | null;
}
