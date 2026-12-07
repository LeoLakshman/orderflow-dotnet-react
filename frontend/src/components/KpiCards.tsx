import React from "react";
import type { AnalyticsSummaryDto, CacheMeta } from "../types/orderflow";

interface KpiCardsProps {
  summary: AnalyticsSummaryDto | null;
  ordersCacheMeta: CacheMeta;
}

const currencyFmt = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
  maximumFractionDigits: 2
});

export const KpiCards: React.FC<KpiCardsProps> = ({ summary, ordersCacheMeta }) => {
  const cacheBadgeClass =
    ordersCacheMeta.cacheStatus === "HIT"
      ? "badge badge-hit"
      : ordersCacheMeta.cacheStatus === "MISS"
      ? "badge badge-miss"
      : "badge badge-neutral";

  return (
    <section aria-label="Key Performance Indicators" className="kpi-grid">
      <article className="kpi-card">
        <p className="kpi-label">Total Revenue</p>
        <p className="kpi-value" data-testid="kpi-revenue">
          {summary ? currencyFmt.format(summary.totalRevenue) : "—"}
        </p>
        <p className="kpi-sub">{summary ? `${summary.totalOrders} total orders` : "Loading..."}</p>
      </article>

      <article className="kpi-card">
        <p className="kpi-label">Pending Invoices</p>
        <p className="kpi-value" data-testid="kpi-pending-invoices">
          {summary ? summary.pendingInvoicesCount : "—"}
        </p>
        <p className="kpi-sub">
          {summary ? `${currencyFmt.format(summary.pendingInvoicesAmount)} open A/R` : "Loading..."}
        </p>
      </article>

      <article className="kpi-card">
        <p className="kpi-label">Avg Fulfillment Time</p>
        <p className="kpi-value" data-testid="kpi-fulfillment">
          {summary ? `${summary.averageFulfillmentHours.toFixed(1)} hrs` : "—"}
        </p>
        <p className="kpi-sub">Order-to-fulfillment SLA</p>
      </article>

      <article className="kpi-card">
        <p className="kpi-label">Redis Cache Hit Ratio</p>
        <p className="kpi-value" data-testid="kpi-cache-ratio">
          {summary ? `${(summary.cacheHitRatio * 100).toFixed(1)}%` : "—"}
        </p>
        <div className="kpi-sub cache-row" aria-live="polite">
          <span className={cacheBadgeClass} data-testid="cache-status-badge">
            X-Cache: {ordersCacheMeta.cacheStatus}
          </span>
          {ordersCacheMeta.responseTimeMs && (
            <span className="latency-pill" data-testid="latency-badge">
              {ordersCacheMeta.responseTimeMs} ms
            </span>
          )}
        </div>
      </article>
    </section>
  );
};
