import React, { useCallback, useEffect, useState } from "react";
import {
  createOrder,
  fetchAnalyticsSummary,
  fetchCustomers,
  fetchInvoices,
  fetchOrders,
  fetchProducts,
  markInvoicePaid,
  updateOrderStatus
} from "./api/client";
import { CreateOrderModal } from "./components/CreateOrderModal";
import { InvoicesPanel } from "./components/InvoicesPanel";
import { KpiCards } from "./components/KpiCards";
import { OrdersTable } from "./components/OrdersTable";
import type {
  AnalyticsSummaryDto,
  CacheMeta,
  CreateOrderRequest,
  CustomerDto,
  InvoiceDto,
  OrderDto,
  OrderStatus,
  PagedResult,
  ProductDto
} from "./types/orderflow";

export const App: React.FC = () => {
  const [summary, setSummary] = useState<AnalyticsSummaryDto | null>(null);
  const [pagedOrders, setPagedOrders] = useState<PagedResult<OrderDto> | null>(null);
  const [ordersCacheMeta, setOrdersCacheMeta] = useState<CacheMeta>({
    cacheStatus: "N/A",
    responseTimeMs: null
  });
  const [invoices, setInvoices] = useState<InvoiceDto[]>([]);
  const [customers, setCustomers] = useState<CustomerDto[]>([]);
  const [products, setProducts] = useState<ProductDto[]>([]);

  const [search, setSearch] = useState<string>("");
  const [statusFilter, setStatusFilter] = useState<string>("All");
  const [page, setPage] = useState<number>(1);
  const [loading, setLoading] = useState<boolean>(true);
  const [bannerError, setBannerError] = useState<string | null>(null);
  const [modalOpen, setModalOpen] = useState<boolean>(false);
  const [activeTab, setActiveTab] = useState<"orders" | "invoices">("orders");

  const loadOrdersAndSummary = useCallback(async () => {
    setLoading(true);
    setBannerError(null);
    try {
      const [ordersRes, summaryRes, invoicesRes] = await Promise.all([
        fetchOrders({ search, status: statusFilter, page, pageSize: 8 }),
        fetchAnalyticsSummary(),
        fetchInvoices(1, 12)
      ]);
      setPagedOrders(ordersRes.data);
      setOrdersCacheMeta(ordersRes.meta);
      setSummary(summaryRes.data);
      setInvoices(invoicesRes.items);
    } catch (err) {
      setBannerError(err instanceof Error ? err.message : "Failed to load dashboard data");
    } finally {
      setLoading(false);
    }
  }, [search, statusFilter, page]);

  useEffect(() => {
    loadOrdersAndSummary();
  }, [loadOrdersAndSummary]);

  useEffect(() => {
    Promise.all([fetchCustomers(), fetchProducts()])
      .then(([custList, prodList]) => {
        setCustomers(custList);
        setProducts(prodList);
      })
      .catch(() => {
        // Non-blocking catalog preload
      });
  }, []);

  const handleCreateOrder = async (request: CreateOrderRequest) => {
    const productMap = new Map(products.map((p) => [p.id, p]));
    const customer = customers.find((c) => c.id === request.customerId);
    const optimisticTotal = request.items.reduce((acc, item) => {
      const p = productMap.get(item.productId);
      return acc + (p ? p.unitPrice * item.quantity : 0);
    }, 0);

    const optimisticOrder: OrderDto = {
      id: -Date.now(),
      orderNumber: "PENDING-SAVE",
      customerId: request.customerId,
      customerName: customer?.name ?? "Customer",
      customerSegment: customer?.segment ?? "Enterprise",
      status: "Pending",
      totalAmount: optimisticTotal,
      notes: request.notes,
      createdAt: new Date().toISOString(),
      fulfilledAt: null,
      items: request.items.map((item, idx) => {
        const p = productMap.get(item.productId);
        return {
          id: -(idx + 1),
          productId: item.productId,
          productSku: p?.sku ?? "",
          productName: p?.name ?? "Product",
          quantity: item.quantity,
          unitPrice: p?.unitPrice ?? 0,
          lineTotal: (p?.unitPrice ?? 0) * item.quantity
        };
      }),
      invoice: null
    };

    const previous = pagedOrders;
    if (pagedOrders) {
      setPagedOrders({
        ...pagedOrders,
        items: [optimisticOrder, ...pagedOrders.items],
        totalCount: pagedOrders.totalCount + 1
      });
    }

    try {
      await createOrder(request);
      await loadOrdersAndSummary();
      const updatedProducts = await fetchProducts();
      setProducts(updatedProducts);
    } catch (err) {
      setPagedOrders(previous);
      throw err;
    }
  };

  const handleStatusUpdate = async (orderId: number, status: OrderStatus) => {
    setBannerError(null);
    try {
      await updateOrderStatus(orderId, status);
      await loadOrdersAndSummary();
    } catch (err) {
      setBannerError(err instanceof Error ? err.message : "Failed to update order status");
    }
  };

  const handleMarkPaid = async (invoiceId: number) => {
    setBannerError(null);
    try {
      await markInvoicePaid(invoiceId);
      await loadOrdersAndSummary();
    } catch (err) {
      setBannerError(err instanceof Error ? err.message : "Failed to settle invoice");
    }
  };

  return (
    <div className="app-shell">
      <header className="top-bar">
        <div>
          <h1 className="app-title">OrderFlow Portal</h1>
          <p className="app-subtitle">
            Enterprise Order, Inventory &amp; Billing Platform (ASP.NET Core 8 · EF Core · Redis)
          </p>
        </div>

        <div className="top-actions">
          <button type="button" className="btn-secondary" onClick={loadOrdersAndSummary}>
            Refresh Data
          </button>
          <button type="button" className="btn-primary" onClick={() => setModalOpen(true)}>
            + New Order
          </button>
        </div>
      </header>

      <main className="main-content">
        {bannerError && (
          <div className="alert-error" role="alert">
            {bannerError}
          </div>
        )}

        <KpiCards summary={summary} ordersCacheMeta={ordersCacheMeta} />

        <div className="tabs-bar" role="tablist" aria-label="Dashboard sections">
          <button
            type="button"
            role="tab"
            aria-selected={activeTab === "orders"}
            className={`tab-btn ${activeTab === "orders" ? "tab-active" : ""}`}
            onClick={() => setActiveTab("orders")}
          >
            Orders ({pagedOrders?.totalCount ?? 0})
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={activeTab === "invoices"}
            className={`tab-btn ${activeTab === "invoices" ? "tab-active" : ""}`}
            onClick={() => setActiveTab("invoices")}
          >
            Invoices ({invoices.length})
          </button>
        </div>

        {activeTab === "orders" ? (
          <OrdersTable
            pagedOrders={pagedOrders}
            loading={loading}
            search={search}
            statusFilter={statusFilter}
            cacheMeta={ordersCacheMeta}
            onSearchChange={(val) => {
              setPage(1);
              setSearch(val);
            }}
            onStatusFilterChange={(val) => {
              setPage(1);
              setStatusFilter(val);
            }}
            onPageChange={setPage}
            onUpdateStatus={handleStatusUpdate}
          />
        ) : (
          <InvoicesPanel invoices={invoices} onMarkPaid={handleMarkPaid} />
        )}
      </main>

      <CreateOrderModal
        isOpen={modalOpen}
        customers={customers}
        products={products}
        onClose={() => setModalOpen(false)}
        onSubmit={handleCreateOrder}
      />
    </div>
  );
};

export default App;
