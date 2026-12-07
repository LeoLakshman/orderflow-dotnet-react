import React from "react";
import type { InvoiceDto } from "../types/orderflow";

interface InvoicesPanelProps {
  invoices: InvoiceDto[];
  onMarkPaid: (invoiceId: number) => void;
}

const currencyFmt = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });

export const InvoicesPanel: React.FC<InvoicesPanelProps> = ({ invoices, onMarkPaid }) => {
  return (
    <section className="panel" aria-labelledby="invoices-heading">
      <div className="panel-header">
        <div>
          <h2 id="invoices-heading">Billing &amp; Invoice Reconciliation</h2>
          <p className="muted-text">Track open A/R balances and settle invoices in real time.</p>
        </div>
      </div>

      <div className="table-wrap">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">Invoice #</th>
              <th scope="col">Order #</th>
              <th scope="col">Customer</th>
              <th scope="col">Amount Due</th>
              <th scope="col">Status</th>
              <th scope="col">Action</th>
            </tr>
          </thead>
          <tbody>
            {invoices.length === 0 ? (
              <tr>
                <td colSpan={6} className="empty-cell">
                  No invoices available.
                </td>
              </tr>
            ) : (
              invoices.map((inv) => (
                <tr key={inv.id}>
                  <td className="mono-code">{inv.invoiceNumber}</td>
                  <td className="mono-code">{inv.orderNumber}</td>
                  <td>{inv.customerName}</td>
                  <td className="numeric-cell">{currencyFmt.format(inv.amountDue)}</td>
                  <td>
                    <span className={`status-pill status-${inv.status.toLowerCase()}`}>{inv.status}</span>
                  </td>
                  <td>
                    {inv.status !== "Paid" ? (
                      <button
                        type="button"
                        className="btn-secondary"
                        onClick={() => onMarkPaid(inv.id)}
                        aria-label={`Mark invoice ${inv.invoiceNumber} as paid`}
                      >
                        Mark Paid
                      </button>
                    ) : (
                      <span className="muted-small">Settled</span>
                    )}
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </section>
  );
};
