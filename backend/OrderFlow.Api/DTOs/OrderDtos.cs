using System.ComponentModel.DataAnnotations;

namespace OrderFlow.Api.DTOs;

public record OrderItemInputDto
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(1, 10000)]
    public int Quantity { get; init; }
}

public record CreateOrderRequest
{
    [Range(1, int.MaxValue)]
    public int CustomerId { get; init; }

    [MaxLength(500)]
    public string Notes { get; init; } = string.Empty;

    [Required, MinLength(1)]
    public List<OrderItemInputDto> Items { get; init; } = new();
}

public record UpdateOrderStatusRequest
{
    [Required]
    public string Status { get; init; } = string.Empty;
}

public record OrderItemDto(
    int Id,
    int ProductId,
    string ProductSku,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal
);

public record InvoiceDto(
    int Id,
    string InvoiceNumber,
    int OrderId,
    string OrderNumber,
    string CustomerName,
    decimal AmountDue,
    string Status,
    DateTimeOffset IssuedAt,
    DateTimeOffset DueAt,
    DateTimeOffset? PaidAt
);

public record OrderDto(
    int Id,
    string OrderNumber,
    int CustomerId,
    string CustomerName,
    string CustomerSegment,
    string Status,
    decimal TotalAmount,
    string Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FulfilledAt,
    List<OrderItemDto> Items,
    InvoiceDto? Invoice
);

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages
);

public record CustomerDto(int Id, string Name, string Email, string Segment, string Region);

public record ProductDto(int Id, string Sku, string Name, string Category, decimal UnitPrice, int StockQuantity);

public record AnalyticsSummaryDto(
    decimal TotalRevenue,
    int TotalOrders,
    int PendingInvoicesCount,
    decimal PendingInvoicesAmount,
    double AverageFulfillmentHours,
    double CacheHitRatio,
    long CacheHits,
    long CacheMisses
);
