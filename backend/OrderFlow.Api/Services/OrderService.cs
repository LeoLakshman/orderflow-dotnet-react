using Microsoft.EntityFrameworkCore;
using OrderFlow.Api.Data;
using OrderFlow.Api.DTOs;
using OrderFlow.Api.Models;

namespace OrderFlow.Api.Services;

public record CachedResult<T>(T Data, bool CacheHit);

public interface IOrderService
{
    Task<CachedResult<PagedResult<OrderDto>>> GetOrdersAsync(string? search, string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CachedResult<OrderDto>> GetOrderByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<OrderDto> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken = default);
    Task<OrderDto> UpdateOrderStatusAsync(int id, string status, CancellationToken cancellationToken = default);
    Task<PagedResult<InvoiceDto>> GetInvoicesAsync(string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<InvoiceDto> MarkInvoicePaidAsync(int invoiceId, CancellationToken cancellationToken = default);
    Task<CachedResult<AnalyticsSummaryDto>> GetAnalyticsSummaryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken = default);
}

public class OrderService : IOrderService
{
    private readonly OrderFlowDbContext _db;
    private readonly ICacheService _cache;

    public OrderService(OrderFlowDbContext db, ICacheService cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<CachedResult<PagedResult<OrderDto>>> GetOrdersAsync(
        string? search,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normSearch = (search ?? string.Empty).Trim().ToLowerInvariant();
        var normStatus = (status ?? string.Empty).Trim();

        var version = await _cache.GetCacheVersionAsync(cancellationToken);
        var cacheKey = $"orders:v{version}:s={normSearch}:st={normStatus}:p={page}:ps={pageSize}";

        var cached = await _cache.GetAsync<PagedResult<OrderDto>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return new CachedResult<PagedResult<OrderDto>>(cached, true);
        }

        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Invoice)
            .AsQueryable();

        if (!string.IsNullOrEmpty(normStatus) && !normStatus.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<OrderStatus>(normStatus, ignoreCase: true, out var parsedStatus))
            {
                query = query.Where(o => o.Status == parsedStatus);
            }
        }

        if (!string.IsNullOrEmpty(normSearch))
        {
            query = query.Where(o =>
                o.OrderNumber.ToLower().Contains(normSearch) ||
                (o.Customer != null && o.Customer.Name.ToLower().Contains(normSearch)) ||
                o.Notes.ToLower().Contains(normSearch));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

        var entities = await query
            .OrderByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = entities.Select(MapOrderDto).ToList();
        var result = new PagedResult<OrderDto>(items, page, pageSize, totalCount, totalPages);

        await _cache.SetAsync(cacheKey, result, cancellationToken: cancellationToken);
        return new CachedResult<PagedResult<OrderDto>>(result, false);
    }

    public async Task<CachedResult<OrderDto>> GetOrderByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var version = await _cache.GetCacheVersionAsync(cancellationToken);
        var cacheKey = $"order:v{version}:id={id}";

        var cached = await _cache.GetAsync<OrderDto>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return new CachedResult<OrderDto>(cached, true);
        }

        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Invoice)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            throw new KeyNotFoundException($"Order with ID {id} was not found.");
        }

        var dto = MapOrderDto(order);
        await _cache.SetAsync(cacheKey, dto, cancellationToken: cancellationToken);
        return new CachedResult<OrderDto>(dto, false);
    }

    public async Task<OrderDto> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken);
        if (customer is null)
        {
            throw new KeyNotFoundException($"Customer {request.CustomerId} does not exist.");
        }

        var requestedProductIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(p => requestedProductIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var orderItems = new List<OrderItem>();
        foreach (var line in request.Items)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                throw new KeyNotFoundException($"Product {line.ProductId} does not exist.");
            }
            if (product.StockQuantity < line.Quantity)
            {
                throw new InvalidOperationException(
                    $"Insufficient stock for SKU {product.Sku}: requested {line.Quantity}, available {product.StockQuantity}."
                );
            }

            product.StockQuantity -= line.Quantity;
            product.UpdatedAt = DateTimeOffset.UtcNow;

            orderItems.Add(new OrderItem
            {
                ProductId = product.Id,
                Product = product,
                Quantity = line.Quantity,
                UnitPrice = product.UnitPrice,
                LineTotal = product.UnitPrice * line.Quantity
            });
        }

        var now = DateTimeOffset.UtcNow;
        var totalAmount = orderItems.Sum(i => i.LineTotal);
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        var order = new Order
        {
            OrderNumber = $"OF-{now:yyMMdd}-{suffix}",
            CustomerId = customer.Id,
            Customer = customer,
            Status = OrderStatus.Pending,
            TotalAmount = totalAmount,
            Notes = request.Notes.Trim(),
            CreatedAt = now,
            Items = orderItems
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);

        var invoice = new Invoice
        {
            InvoiceNumber = $"INV-{now:yyMMdd}-{suffix}",
            OrderId = order.Id,
            Order = order,
            AmountDue = totalAmount,
            Status = InvoiceStatus.Pending,
            IssuedAt = now,
            DueAt = now.AddDays(30)
        };
        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync(cancellationToken);

        await tx.CommitAsync(cancellationToken);
        await _cache.InvalidateAllAsync(cancellationToken);

        return MapOrderDto(order);
    }

    public async Task<OrderDto> UpdateOrderStatusAsync(int id, string status, CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var newStatus))
        {
            throw new ArgumentException($"Invalid order status '{status}'.");
        }

        var order = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Invoice)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            throw new KeyNotFoundException($"Order with ID {id} was not found.");
        }

        order.Status = newStatus;
        if (newStatus is OrderStatus.Fulfilled or OrderStatus.Invoiced && order.FulfilledAt is null)
        {
            order.FulfilledAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateAllAsync(cancellationToken);

        return MapOrderDto(order);
    }

    public async Task<PagedResult<InvoiceDto>> GetInvoicesAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Invoices
            .AsNoTracking()
            .Include(i => i.Order)
            .ThenInclude(o => o!.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<InvoiceStatus>(status, ignoreCase: true, out var parsed))
            {
                query = query.Where(i => i.Status == parsed);
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

        var items = await query
            .OrderByDescending(i => i.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new InvoiceDto(
                i.Id,
                i.InvoiceNumber,
                i.OrderId,
                i.Order != null ? i.Order.OrderNumber : string.Empty,
                i.Order != null && i.Order.Customer != null ? i.Order.Customer.Name : string.Empty,
                i.AmountDue,
                i.Status.ToString(),
                i.IssuedAt,
                i.DueAt,
                i.PaidAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<InvoiceDto>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<InvoiceDto> MarkInvoicePaidAsync(int invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await _db.Invoices
            .Include(i => i.Order)
            .ThenInclude(o => o!.Customer)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);

        if (invoice is null)
        {
            throw new KeyNotFoundException($"Invoice {invoiceId} was not found.");
        }

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaidAt = DateTimeOffset.UtcNow;
        if (invoice.Order is not null)
        {
            invoice.Order.Status = OrderStatus.Invoiced;
            invoice.Order.FulfilledAt ??= DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateAllAsync(cancellationToken);

        return new InvoiceDto(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.OrderId,
            invoice.Order?.OrderNumber ?? string.Empty,
            invoice.Order?.Customer?.Name ?? string.Empty,
            invoice.AmountDue,
            invoice.Status.ToString(),
            invoice.IssuedAt,
            invoice.DueAt,
            invoice.PaidAt
        );
    }

    public async Task<CachedResult<AnalyticsSummaryDto>> GetAnalyticsSummaryAsync(CancellationToken cancellationToken = default)
    {
        var version = await _cache.GetCacheVersionAsync(cancellationToken);
        var cacheKey = $"analytics:v{version}:summary";

        var cached = await _cache.GetAsync<AnalyticsSummaryDto>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            var refreshed = cached with
            {
                CacheHitRatio = _cache.HitRatio,
                CacheHits = _cache.Hits,
                CacheMisses = _cache.Misses
            };
            return new CachedResult<AnalyticsSummaryDto>(refreshed, true);
        }

        var orders = await _db.Orders.AsNoTracking().ToListAsync(cancellationToken);
        var invoices = await _db.Invoices.AsNoTracking().ToListAsync(cancellationToken);

        var totalRevenue = orders.Sum(o => o.TotalAmount);
        var pendingInvoices = invoices.Where(i => i.Status != InvoiceStatus.Paid).ToList();
        var fulfilledOrders = orders.Where(o => o.FulfilledAt.HasValue).ToList();
        var avgFulfillmentHours = fulfilledOrders.Count == 0
            ? 0.0
            : Math.Round(fulfilledOrders.Average(o => (o.FulfilledAt!.Value - o.CreatedAt).TotalHours), 2);

        var summary = new AnalyticsSummaryDto(
            TotalRevenue: totalRevenue,
            TotalOrders: orders.Count,
            PendingInvoicesCount: pendingInvoices.Count,
            PendingInvoicesAmount: pendingInvoices.Sum(i => i.AmountDue),
            AverageFulfillmentHours: avgFulfillmentHours,
            CacheHitRatio: _cache.HitRatio,
            CacheHits: _cache.Hits,
            CacheMisses: _cache.Misses
        );

        await _cache.SetAsync(cacheKey, summary, cancellationToken: cancellationToken);
        return new CachedResult<AnalyticsSummaryDto>(summary, false);
    }

    public async Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Customers
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CustomerDto(c.Id, c.Name, c.Email, c.Segment, c.Region))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Products
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new ProductDto(p.Id, p.Sku, p.Name, p.Category, p.UnitPrice, p.StockQuantity))
            .ToListAsync(cancellationToken);
    }

    private static OrderDto MapOrderDto(Order order)
    {
        var itemDtos = order.Items.Select(i => new OrderItemDto(
            i.Id,
            i.ProductId,
            i.Product?.Sku ?? string.Empty,
            i.Product?.Name ?? string.Empty,
            i.Quantity,
            i.UnitPrice,
            i.LineTotal
        )).ToList();

        InvoiceDto? invoiceDto = order.Invoice is null
            ? null
            : new InvoiceDto(
                order.Invoice.Id,
                order.Invoice.InvoiceNumber,
                order.Id,
                order.OrderNumber,
                order.Customer?.Name ?? string.Empty,
                order.Invoice.AmountDue,
                order.Invoice.Status.ToString(),
                order.Invoice.IssuedAt,
                order.Invoice.DueAt,
                order.Invoice.PaidAt
            );

        return new OrderDto(
            order.Id,
            order.OrderNumber,
            order.CustomerId,
            order.Customer?.Name ?? string.Empty,
            order.Customer?.Segment ?? string.Empty,
            order.Status.ToString(),
            order.TotalAmount,
            order.Notes,
            order.CreatedAt,
            order.FulfilledAt,
            itemDtos,
            invoiceDto
        );
    }
}
