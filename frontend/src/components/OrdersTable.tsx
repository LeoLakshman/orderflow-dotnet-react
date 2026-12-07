import React from "react";
import type { CacheMeta, OrderDto, OrderStatus, PagedResult } from "../types/orderflow";

interface OrdersTableProps {
  pagedOrders: PagedResult<OrderDto> | null;
  loading: boolean;
  search: string;
  statusFilter: string;
  cacheMeta: CacheMeta;
  onSearchChange: (value: string) => void;
  onStatusFilterChange: (value: string) => void;
  onPageChange: (page: number) => void;
  onUpdateStatus: (orderId: number, status: OrderStatus) => void;
}

const ORDER_STATUSES: OrderStatus[] = ["Pending", "Processing", "Fulfilled", "Invoiced"];
const currencyFmt = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });

export const OrdersTable: React.FC<OrdersTableProps> = ({
  pagedOrders,
  loading,
  search,
  statusFilter,
  cacheMeta,
  onSearchChange,
  onStatusFilterChange,
  onPageChange,
  onUpdateStatus
}) => {
  return (
    <section className="panel" aria-labelledby="orders-heading">
      <div className="panel-header">
        <div>
          <h2 id="orders-heading">Orders &amp; Billing</h2>
          <p className="muted-text">
            Live Redis read-through cache:{" "}
            <strong data-testid="table-cache-indicator">
              {cacheMeta.cacheStatus}
              {cacheMeta.responseTimeMs ? ` (${cacheMeta.responseTimeMs} ms)` : ""}
            </strong>
          </p>
        </div>

        <div className="controls-row">
          <label htmlFor="order-search" className="sr-only">
            Search orders
          </label>
          <input
            id="order-search"
            type="search"
            className="input-field"
            placeholder="Search order #, customer, or notes..."
            value={search}
            onChange={(e) => onSearchChange(e.target.value)}
            aria-label="Search orders by order number, customer, or notes"
          />

          <label htmlFor="status-filter" className="sr-only">
            Filter by status
          </label>
          <select
            id="status-filter"
            className="select-field"
            value={statusFilter}
            onChange={(e) => onStatusFilterChange(e.target.value)}
            aria-label="Filter orders by status"
          >
            <option value="All">All Statuses</option>
            {ORDER_STATUSES.map((st) => (
              <option key={st} value={st}>
                {st}
              </option>
            ))}
          </select>
        </div>
      </div>

      <div className="table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">Order #</th>
              <th scope="col">Customer</th>
              <th scope="col">Items</th>
              <th scope="col">Total</th>
              <th scope="col">Order Status</th>
              <th scope="col">Invoice</th>
              <th scope="col">Update Status</th>
            </tr>
          </thead>
          <tbody>
            {loading && !pagedOrders ? (
              <tr>
                <td colSpan={7} className="empty-cell">
                  Loading orders...
                </td>
              </tr>
            ) : !pagedOrders || pagedOrders.items.length === 0 ? (
              <tr>
                <td colSpan={7} className="empty-cell">
                  No orders match the current filter.
                </td>
              </tr>
            ) : (
              pagedOrders.items.map((order) => (
                <tr key={order.id}>
                  <td>
                    <span className="mono-code">{order.orderNumber}</span>
                    {order.notes && <div className="muted-small">{order.notes}</div>}
                  </td>
                  <td>
                    <div>{order.customerName}</div>
                    <div className="muted-small">{order.customerSegment}</div>
                  </td>
                  <td>
                    {order.items.reduce((acc, i) => acc + i.quantity, 0)} units (
                    {order.items.length} SKU{order.items.length === 1 ? "" : "s"})
                  </td>
                  <td className="numeric-cell">{currencyFmt.format(order.totalAmount)}</td>
                  <td>
                    <span className={`status-pill status-${order.status.toLowerCase()}`}>
                      {order.status}
                    </span>
                  </td>
                  <td>
                    {order.invoice ? (
                      <div>
                        <span className="mono-code">{order.invoice.invoiceNumber}</span>{" "}
                        <span className={`status-pill status-${order.invoice.status.toLowerCase()}`}>
                          {order.invoice.status}
                        </span>
                      </div>
                    ) : (
                      "—"
                    )}
                  </td>
                  <td>
                    <select
                      aria-label={`Change status for ${order.orderNumber}`}
                      className="select-field select-compact"
                      value={order.status}
                      onChange={(e) => onUpdateStatus(order.id, e.target.value as OrderStatus)}
                    >
                      {ORDER_STATUSES.map((st) => (
                        <option key={st} value={st}>
                          {st}
                        </option>
                      ))}
                    </select>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      {pagedOrders && (
        <nav className="pagination-bar" aria-label="Orders pagination">
          <span className="muted-text">
            Page {pagedOrders.page} of {pagedOrders.totalPages} ({pagedOrders.totalCount} total)
          </span>
          <div className="pagination-buttons">
            <button
              type="button"
              className="btn-secondary"
              disabled={pagedOrders.page <= 1}
              onClick={() => onPageChange(pagedOrders.page - 1)}
            >
              Previous
            </button>
            <button
              type="button"
              className="btn-secondary"
              disabled={pagedOrders.page >= pagedOrders.totalPages}
              onClick={() => onPageChange(pagedOrders.page + 1)}
            >
              Next
            </button>
          </div>
        </nav>
      )}
    </section>
  );
};
