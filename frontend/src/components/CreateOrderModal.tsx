import React, { useEffect, useState } from "react";
import type { CreateOrderRequest, CustomerDto, ProductDto } from "../types/orderflow";

interface CreateOrderModalProps {
  isOpen: boolean;
  customers: CustomerDto[];
  products: ProductDto[];
  onClose: () => void;
  onSubmit: (request: CreateOrderRequest) => Promise<void>;
}

interface DraftLine {
  productId: number;
  quantity: number;
}

const currencyFmt = new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" });

export const CreateOrderModal: React.FC<CreateOrderModalProps> = ({
  isOpen,
  customers,
  products,
  onClose,
  onSubmit
}) => {
  const [customerId, setCustomerId] = useState<number>(customers[0]?.id ?? 0);
  const [notes, setNotes] = useState<string>("");
  const [lines, setLines] = useState<DraftLine[]>([
    { productId: products[0]?.id ?? 0, quantity: 1 }
  ]);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState<boolean>(false);

  useEffect(() => {
    if (customers.length > 0 && customerId === 0) {
      setCustomerId(customers[0].id);
    }
    if (products.length > 0 && lines.length === 1 && lines[0].productId === 0) {
      setLines([{ productId: products[0].id, quantity: 1 }]);
    }
  }, [customers, products, customerId, lines]);

  useEffect(() => {
    if (!isOpen) return;
    const handleKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") onClose();
    };
    window.addEventListener("keydown", handleKey);
    return () => window.removeEventListener("keydown", handleKey);
  }, [isOpen, onClose]);

  if (!isOpen) return null;

  const productMap = new Map(products.map((p) => [p.id, p]));
  const computedTotal = lines.reduce((sum, line) => {
    const prod = productMap.get(line.productId);
    return sum + (prod ? prod.unitPrice * (Number.isFinite(line.quantity) ? line.quantity : 0) : 0);
  }, 0);

  const handleAddLine = () => {
    const defaultProd = products[0]?.id ?? 0;
    setLines((prev) => [...prev, { productId: defaultProd, quantity: 1 }]);
  };

  const handleRemoveLine = (index: number) => {
    setLines((prev) => prev.filter((_, idx) => idx !== index));
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    if (!customerId) {
      setError("Please select a customer.");
      return;
    }
    if (lines.length === 0) {
      setError("Add at least one line item.");
      return;
    }
    for (const line of lines) {
      if (!line.productId || line.quantity < 1) {
        setError("Every line item must have a valid product and quantity >= 1.");
        return;
      }
      const prod = productMap.get(line.productId);
      if (prod && line.quantity > prod.stockQuantity) {
        setError(`Quantity for ${prod.name} exceeds available stock (${prod.stockQuantity}).`);
        return;
      }
    }

    setSubmitting(true);
    try {
      await onSubmit({ customerId, notes, items: lines });
      setNotes("");
      setLines([{ productId: products[0]?.id ?? 0, quantity: 1 }]);
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to create order");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="modal-backdrop" role="presentation" onClick={onClose}>
      <div
        className="modal-dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby="create-order-title"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-header">
          <h2 id="create-order-title">Create Enterprise Order</h2>
          <button
            type="button"
            className="btn-icon"
            onClick={onClose}
            aria-label="Close create order modal"
          >
            ✕
          </button>
        </div>

        <form onSubmit={handleSubmit} noValidate>
          {error && (
            <div className="alert-error" role="alert">
              {error}
            </div>
          )}

          <div className="form-group">
            <label htmlFor="customer-select">Customer Account</label>
            <select
              id="customer-select"
              className="select-field"
              value={customerId}
              onChange={(e) => setCustomerId(Number(e.target.value))}
            >
              {customers.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name} ({c.segment})
                </option>
              ))}
            </select>
          </div>

          <fieldset className="lines-fieldset">
            <legend>Order Line Items</legend>
            {lines.map((line, idx) => {
              const prod = productMap.get(line.productId);
              const lineTotal = prod ? prod.unitPrice * line.quantity : 0;
              return (
                <div className="line-row" key={idx}>
                  <select
                    aria-label={`Product for line ${idx + 1}`}
                    className="select-field"
                    value={line.productId}
                    onChange={(e) => {
                      const nextPid = Number(e.target.value);
                      setLines((prev) =>
                        prev.map((item, i) => (i === idx ? { ...item, productId: nextPid } : item))
                      );
                    }}
                  >
                    {products.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.name} ({currencyFmt.format(p.unitPrice)} | Stock: {p.stockQuantity})
                      </option>
                    ))}
                  </select>

                  <input
                    type="number"
                    min={1}
                    max={10000}
                    aria-label={`Quantity for line ${idx + 1}`}
                    className="input-field qty-input"
                    value={line.quantity}
                    onChange={(e) => {
                      const nextQty = Number(e.target.value);
                      setLines((prev) =>
                        prev.map((item, i) => (i === idx ? { ...item, quantity: nextQty } : item))
                      );
                    }}
                  />

                  <span className="line-total" data-testid={`line-total-${idx}`}>
                    {currencyFmt.format(lineTotal)}
                  </span>

                  {lines.length > 1 && (
                    <button
                      type="button"
                      className="btn-secondary"
                      onClick={() => handleRemoveLine(idx)}
                      aria-label={`Remove line ${idx + 1}`}
                    >
                      Remove
                    </button>
                  )}
                </div>
              );
            })}

            <button type="button" className="btn-secondary" onClick={handleAddLine}>
              + Add Line Item
            </button>
          </fieldset>

          <div className="form-group">
            <label htmlFor="order-notes">Fulfillment Notes (Optional)</label>
            <input
              id="order-notes"
              type="text"
              className="input-field"
              maxLength={500}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="e.g., Cold-chain expedited delivery"
            />
          </div>

          <div className="modal-footer">
            <div className="grand-total" data-testid="modal-grand-total">
              Order Total: <strong>{currencyFmt.format(computedTotal)}</strong>
            </div>
            <div className="footer-actions">
              <button type="button" className="btn-secondary" onClick={onClose}>
                Cancel
              </button>
              <button type="submit" className="btn-primary" disabled={submitting}>
                {submitting ? "Submitting..." : "Submit Order"}
              </button>
            </div>
          </div>
        </form>
      </div>
    </div>
  );
};
