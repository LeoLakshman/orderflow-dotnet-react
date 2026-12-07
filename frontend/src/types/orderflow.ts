export type OrderStatus = "Pending" | "Processing" | "Fulfilled" | "Invoiced";
export type InvoiceStatus = "Pending" | "Paid" | "Overdue";

export interface OrderItemDto {
  id: number;
  productId: number;
  productSku: string;
  productName: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

export interface InvoiceDto {
  id: number;
  invoiceNumber: string;
  orderId: number;
  orderNumber: string;
  customerName: string;
  amountDue: number;
  status: InvoiceStatus;
  issuedAt: string;
  dueAt: string;
  paidAt: string | null;
}

export interface OrderDto {
  id: number;
  orderNumber: string;
  customerId: number;
  customerName: string;
  customerSegment: string;
  status: OrderStatus;
  totalAmount: number;
  notes: string;
  createdAt: string;
  fulfilledAt: string | null;
  items: OrderItemDto[];
  invoice: InvoiceDto | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface CustomerDto {
  id: number;
  name: string;
  email: string;
  segment: string;
  region: string;
}

export interface ProductDto {
  id: number;
  sku: string;
  name: string;
  category: string;
  unitPrice: number;
  stockQuantity: number;
}

export interface AnalyticsSummaryDto {
  totalRevenue: number;
  totalOrders: number;
  pendingInvoicesCount: number;
  pendingInvoicesAmount: number;
  averageFulfillmentHours: number;
  cacheHitRatio: number;
  cacheHits: number;
  cacheMisses: number;
}

export interface CreateOrderItemInput {
  productId: number;
  quantity: number;
}

export interface CreateOrderRequest {
  customerId: number;
  notes: string;
  items: CreateOrderItemInput[];
}

export interface CacheMeta {
  cacheStatus: "HIT" | "MISS" | "N/A";
  responseTimeMs: string | null;
}

export interface ApiResponseWithCache<T> {
  data: T;
  meta: CacheMeta;
}
