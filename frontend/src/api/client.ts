import type {
  AnalyticsSummaryDto,
  ApiResponseWithCache,
  CacheMeta,
  CreateOrderRequest,
  CustomerDto,
  InvoiceDto,
  OrderDto,
  OrderStatus,
  PagedResult,
  ProductDto
} from "../types/orderflow";

const API_BASE = import.meta.env.VITE_API_BASE_URL ?? "";

function extractCacheMeta(headers: Headers): CacheMeta {
  const rawCache = headers.get("X-Cache")?.toUpperCase();
  const cacheStatus = rawCache === "HIT" || rawCache === "MISS" ? rawCache : "N/A";
  const responseTimeMs = headers.get("X-Response-Time-Ms");
  return { cacheStatus, responseTimeMs };
}

async function parseError(response: Response): Promise<string> {
  try {
    const body = await response.json();
    if (body?.detail) return String(body.detail);
    if (body?.title) return String(body.title);
    if (body?.errors) {
      return Object.values(body.errors).flat().join("; ");
    }
  } catch {
    // ignore JSON parse failure
  }
  return `HTTP ${response.status} ${response.statusText}`;
}

export async function fetchOrders(params: {
  search?: string;
  status?: string;
  page?: number;
  pageSize?: number;
}): Promise<ApiResponseWithCache<PagedResult<OrderDto>>> {
  const query = new URLSearchParams();
  if (params.search) query.set("search", params.search);
  if (params.status && params.status !== "All") query.set("status", params.status);
  query.set("page", String(params.page ?? 1));
  query.set("pageSize", String(params.pageSize ?? 8));

  const res = await fetch(`${API_BASE}/api/orders?${query.toString()}`);
  if (!res.ok) throw new Error(await parseError(res));
  const data: PagedResult<OrderDto> = await res.json();
  return { data, meta: extractCacheMeta(res.headers) };
}

export async function createOrder(payload: CreateOrderRequest): Promise<OrderDto> {
  const res = await fetch(`${API_BASE}/api/orders`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(await parseError(res));
  return res.json();
}

export async function updateOrderStatus(orderId: number, status: OrderStatus): Promise<OrderDto> {
  const res = await fetch(`${API_BASE}/api/orders/${orderId}/status`, {
    method: "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ status })
  });
  if (!res.ok) throw new Error(await parseError(res));
  return res.json();
}

export async function fetchInvoices(page = 1, pageSize = 8): Promise<PagedResult<InvoiceDto>> {
  const res = await fetch(`${API_BASE}/api/invoices?page=${page}&pageSize=${pageSize}`);
  if (!res.ok) throw new Error(await parseError(res));
  return res.json();
}

export async function markInvoicePaid(invoiceId: number): Promise<InvoiceDto> {
  const res = await fetch(`${API_BASE}/api/invoices/${invoiceId}/pay`, { method: "POST" });
  if (!res.ok) throw new Error(await parseError(res));
  return res.json();
}

export async function fetchAnalyticsSummary(): Promise<ApiResponseWithCache<AnalyticsSummaryDto>> {
  const res = await fetch(`${API_BASE}/api/analytics/summary`);
  if (!res.ok) throw new Error(await parseError(res));
  const data: AnalyticsSummaryDto = await res.json();
  return { data, meta: extractCacheMeta(res.headers) };
}

export async function fetchCustomers(): Promise<CustomerDto[]> {
  const res = await fetch(`${API_BASE}/api/customers`);
  if (!res.ok) throw new Error(await parseError(res));
  return res.json();
}

export async function fetchProducts(): Promise<ProductDto[]> {
  const res = await fetch(`${API_BASE}/api/products`);
  if (!res.ok) throw new Error(await parseError(res));
  return res.json();
}
