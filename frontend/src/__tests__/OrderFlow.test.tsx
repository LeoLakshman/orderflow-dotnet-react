import { describe, expect, it, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { fetchOrders } from "../api/client";
import { CreateOrderModal } from "../components/CreateOrderModal";
import { KpiCards } from "../components/KpiCards";
import { OrdersTable } from "../components/OrdersTable";
import type { CustomerDto, OrderDto, PagedResult, ProductDto } from "../types/orderflow";

const sampleCustomers: CustomerDto[] = [
  { id: 1, name: "Northstar Logistics", email: "ops@northstar.io", segment: "Enterprise", region: "NA" }
];

const sampleProducts: ProductDto[] = [
  { id: 10, sku: "OF-EDGE-100", name: "Edge Gateway Node", category: "Hardware", unitPrice: 1250, stockQuantity: 20 },
  { id: 11, sku: "OF-SENSOR-300", name: "Cold-Chain Sensor", category: "IoT", unitPrice: 500, stockQuantity: 5 }
];

const sampleOrders: PagedResult<OrderDto> = {
  items: [
    {
      id: 1,
      orderNumber: "OF-1001",
      customerId: 1,
      customerName: "Northstar Logistics",
      customerSegment: "Enterprise",
      status: "Pending",
      totalAmount: 2500,
      notes: "Urgent hub order",
      createdAt: "2026-12-01T10:00:00Z",
      fulfilledAt: null,
      items: [
        {
          id: 1,
          productId: 10,
          productSku: "OF-EDGE-100",
          productName: "Edge Gateway Node",
          quantity: 2,
          unitPrice: 1250,
          lineTotal: 2500
        }
      ],
      invoice: {
        id: 1,
        invoiceNumber: "INV-5001",
        orderId: 1,
        orderNumber: "OF-1001",
        customerName: "Northstar Logistics",
        amountDue: 2500,
        status: "Pending",
        issuedAt: "2026-12-01T10:00:00Z",
        dueAt: "2026-12-31T10:00:00Z",
        paidAt: null
      }
    }
  ],
  page: 1,
  pageSize: 8,
  totalCount: 1,
  totalPages: 2
};

describe("OrderFlow Frontend", () => {
  it("extracts X-Cache and X-Response-Time-Ms headers in fetchOrders", async () => {
    const mockFetch = vi.fn().mockResolvedValue(
      new Response(JSON.stringify(sampleOrders), {
        status: 200,
        headers: {
          "Content-Type": "application/json",
          "X-Cache": "HIT",
          "X-Response-Time-Ms": "1.84"
        }
      })
    );
    vi.stubGlobal("fetch", mockFetch);

    const res = await fetchOrders({ search: "OF-1001", status: "Pending", page: 1 });
    expect(res.meta.cacheStatus).toBe("HIT");
    expect(res.meta.responseTimeMs).toBe("1.84");
    expect(res.data.items[0].orderNumber).toBe("OF-1001");
    vi.unstubAllGlobals();
  });

  it("renders KPI summary cards and live cache badge", () => {
    render(
      <KpiCards
        summary={{
          totalRevenue: 15800,
          totalOrders: 5,
          pendingInvoicesCount: 3,
          pendingInvoicesAmount: 8200,
          averageFulfillmentHours: 14.5,
          cacheHitRatio: 0.75,
          cacheHits: 3,
          cacheMisses: 1
        }}
        ordersCacheMeta={{ cacheStatus: "HIT", responseTimeMs: "2.10" }}
      />
    );

    expect(screen.getByTestId("kpi-revenue")).toHaveTextContent("$15,800.00");
    expect(screen.getByTestId("kpi-pending-invoices")).toHaveTextContent("3");
    expect(screen.getByTestId("kpi-fulfillment")).toHaveTextContent("14.5 hrs");
    expect(screen.getByTestId("kpi-cache-ratio")).toHaveTextContent("75.0%");
    expect(screen.getByTestId("cache-status-badge")).toHaveTextContent("X-Cache: HIT");
  });

  it("supports search, status filter, and pagination callbacks in OrdersTable", async () => {
    const user = userEvent.setup();
    const onSearchChange = vi.fn();
    const onStatusChange = vi.fn();
    const onPageChange = vi.fn();

    render(
      <OrdersTable
        pagedOrders={sampleOrders}
        loading={false}
        search=""
        statusFilter="All"
        cacheMeta={{ cacheStatus: "MISS", responseTimeMs: "14.2" }}
        onSearchChange={onSearchChange}
        onStatusFilterChange={onStatusChange}
        onPageChange={onPageChange}
        onUpdateStatus={vi.fn()}
      />
    );

    expect(screen.getByText("OF-1001")).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText(/Filter orders by status/i), "Fulfilled");
    expect(onStatusChange).toHaveBeenCalledWith("Fulfilled");

    await user.click(screen.getByRole("button", { name: "Next" }));
    expect(onPageChange).toHaveBeenCalledWith(2);
  });

  it("calculates line totals, validates stock limits, and submits CreateOrderModal", async () => {
    const user = userEvent.setup();
    const onSubmit = vi.fn().mockResolvedValue(undefined);
    const onClose = vi.fn();

    render(
      <CreateOrderModal
        isOpen={true}
        customers={sampleCustomers}
        products={sampleProducts}
        onClose={onClose}
        onSubmit={onSubmit}
      />
    );

    // Default 1 x $1,250 = $1,250.00
    expect(screen.getByTestId("modal-grand-total")).toHaveTextContent("$1,250.00");

    const qtyInput = screen.getByLabelText("Quantity for line 1");
    await user.clear(qtyInput);
    await user.type(qtyInput, "3");
    expect(screen.getByTestId("modal-grand-total")).toHaveTextContent("$3,750.00");

    // Exceed stock (stock=20)
    await user.clear(qtyInput);
    await user.type(qtyInput, "25");
    await user.click(screen.getByRole("button", { name: "Submit Order" }));
    expect(screen.getByRole("alert")).toHaveTextContent("exceeds available stock");
    expect(onSubmit).not.toHaveBeenCalled();

    // Valid quantity
    await user.clear(qtyInput);
    await user.type(qtyInput, "2");
    await user.click(screen.getByRole("button", { name: "Submit Order" }));
    expect(onSubmit).toHaveBeenCalledWith({
      customerId: 1,
      notes: "",
      items: [{ productId: 10, quantity: 2 }]
    });
  });
});
