using Microsoft.EntityFrameworkCore;
using OrderFlow.Api.Models;

namespace OrderFlow.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(OrderFlowDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Customers.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        var customers = new List<Customer>
        {
            new() { Name = "Northstar Logistics Group", Email = "procurement@northstar.io", Segment = "Enterprise", Region = "North America", CreatedAt = now.AddDays(-30) },
            new() { Name = "Beacon Health Systems", Email = "supplychain@beaconhealth.org", Segment = "Healthcare", Region = "Midwest", CreatedAt = now.AddDays(-25) },
            new() { Name = "Apex Retail Partners", Email = "orders@apexretail.com", Segment = "Mid-Market", Region = "West", CreatedAt = now.AddDays(-20) },
            new() { Name = "Vanguard BioLabs", Email = "purchasing@vanguardbio.com", Segment = "Life Sciences", Region = "Northeast", CreatedAt = now.AddDays(-15) }
        };
        db.Customers.AddRange(customers);
        await db.SaveChangesAsync(cancellationToken);

        var products = new List<Product>
        {
            new() { Sku = "OF-EDGE-100", Name = "Edge Telemetry Gateway Node", Category = "Hardware", UnitPrice = 1250.00m, StockQuantity = 85, UpdatedAt = now },
            new() { Sku = "OF-CLOUD-200", Name = "Enterprise Cluster License (Annual)", Category = "Software", UnitPrice = 4800.00m, StockQuantity = 250, UpdatedAt = now },
            new() { Sku = "OF-SENSOR-300", Name = "Cold-Chain IoT Sensor Pack (10x)", Category = "IoT", UnitPrice = 640.00m, StockQuantity = 140, UpdatedAt = now },
            new() { Sku = "OF-SUPPORT-400", Name = "24/7 Tier-3 SLA Support Retainer", Category = "Services", UnitPrice = 2100.00m, StockQuantity = 500, UpdatedAt = now }
        };
        db.Products.AddRange(products);
        await db.SaveChangesAsync(cancellationToken);

        var seedOrders = new List<(Customer Cust, OrderStatus Status, int HoursAgo, int? FulfilledHoursAgo, (Product Prod, int Qty)[] Lines, InvoiceStatus InvStatus, string Note)>
        {
            (customers[0], OrderStatus.Invoiced, 96, 84, new[] { (products[1], 2), (products[0], 3) }, InvoiceStatus.Paid, "Q4 regional hub expansion"),
            (customers[1], OrderStatus.Fulfilled, 48, 36, new[] { (products[2], 5), (products[3], 1) }, InvoiceStatus.Pending, "Cold-chain hospital rollout"),
            (customers[2], OrderStatus.Processing, 18, null, new[] { (products[0], 4) }, InvoiceStatus.Pending, "Priority depot replenishment"),
            (customers[3], OrderStatus.Pending, 4, null, new[] { (products[1], 1), (products[2], 2) }, InvoiceStatus.Pending, "New lab onboarding order"),
            (customers[0], OrderStatus.Invoiced, 140, 122, new[] { (products[3], 2) }, InvoiceStatus.Overdue, "Annual SLA renewal")
        };

        for (var idx = 0; idx < seedOrders.Count; idx++)
        {
            var spec = seedOrders[idx];
            var created = now.AddHours(-spec.HoursAgo);
            var fulfilled = spec.FulfilledHoursAgo.HasValue ? now.AddHours(-spec.FulfilledHoursAgo.Value) : (DateTimeOffset?)null;

            var items = spec.Lines.Select(line => new OrderItem
            {
                ProductId = line.Prod.Id,
                Quantity = line.Qty,
                UnitPrice = line.Prod.UnitPrice,
                LineTotal = line.Prod.UnitPrice * line.Qty
            }).ToList();

            var total = items.Sum(i => i.LineTotal);
            var orderNum = $"OF-{1001 + idx}";

            var order = new Order
            {
                OrderNumber = orderNum,
                CustomerId = spec.Cust.Id,
                Status = spec.Status,
                TotalAmount = total,
                Notes = spec.Note,
                CreatedAt = created,
                FulfilledAt = fulfilled,
                Items = items
            };
            db.Orders.Add(order);
            await db.SaveChangesAsync(cancellationToken);

            db.Invoices.Add(new Invoice
            {
                InvoiceNumber = $"INV-{5001 + idx}",
                OrderId = order.Id,
                AmountDue = total,
                Status = spec.InvStatus,
                IssuedAt = created,
                DueAt = spec.InvStatus == InvoiceStatus.Overdue ? created.AddDays(-5) : created.AddDays(30),
                PaidAt = spec.InvStatus == InvoiceStatus.Paid ? created.AddDays(2) : null
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
