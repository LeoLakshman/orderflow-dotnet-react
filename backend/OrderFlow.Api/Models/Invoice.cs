namespace OrderFlow.Api.Models;

public enum InvoiceStatus
{
    Pending,
    Paid,
    Overdue
}

public class Invoice
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public decimal AmountDue { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Pending;
    public DateTimeOffset IssuedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset DueAt { get; set; } = DateTimeOffset.UtcNow.AddDays(30);
    public DateTimeOffset? PaidAt { get; set; }
}
