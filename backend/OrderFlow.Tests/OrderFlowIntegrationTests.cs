using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OrderFlow.Tests;

public class OrderFlowIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthyDatabaseAndCacheStatus()
    {
        using var factory = new OrderFlowWebFactory();
        var client = factory.CreateClient();

        var resp = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("healthy", body.GetProperty("status").GetString());
        Assert.Equal("up", body.GetProperty("database").GetString());
        Assert.Equal("sqlite", body.GetProperty("provider").GetString());
    }

    [Fact]
    public async Task OrdersAndCache_MissThenHit_ThenInvalidatedOnCreateWithInvoiceAndStockUpdate()
    {
        using var factory = new OrderFlowWebFactory();
        var client = factory.CreateClient();

        // 1. First read -> MISS
        var r1 = await client.GetAsync("/api/orders?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal("MISS", r1.Headers.GetValues("X-Cache").Single());

        // 2. Second read -> HIT
        var r2 = await client.GetAsync("/api/orders?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.Equal("HIT", r2.Headers.GetValues("X-Cache").Single());

        // Check initial product stock
        var productsBefore = await client.GetFromJsonAsync<JsonElement>("/api/products", JsonOpts);
        var targetProd = productsBefore.EnumerateArray().First();
        var prodId = targetProd.GetProperty("id").GetInt32();
        var stockBefore = targetProd.GetProperty("stockQuantity").GetInt32();
        var unitPrice = targetProd.GetProperty("unitPrice").GetDecimal();

        var customers = await client.GetFromJsonAsync<JsonElement>("/api/customers", JsonOpts);
        var custId = customers.EnumerateArray().First().GetProperty("id").GetInt32();

        // 3. Transactional Order Creation
        var createResp = await client.PostAsJsonAsync("/api/orders", new
        {
            customerId = custId,
            notes = "xUnit transactional order test",
            items = new[] { new { productId = prodId, quantity = 2 } }
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal(unitPrice * 2, created.GetProperty("totalAmount").GetDecimal());
        Assert.Equal("Pending", created.GetProperty("invoice").GetProperty("status").GetString());
        Assert.Equal(unitPrice * 2, created.GetProperty("invoice").GetProperty("amountDue").GetDecimal());

        // Verify inventory decremented
        var productsAfter = await client.GetFromJsonAsync<JsonElement>("/api/products", JsonOpts);
        var updatedProd = productsAfter.EnumerateArray().First(p => p.GetProperty("id").GetInt32() == prodId);
        Assert.Equal(stockBefore - 2, updatedProd.GetProperty("stockQuantity").GetInt32());

        // 4. Subsequent GET /api/orders must be MISS (cache invalidated on write)
        var r3 = await client.GetAsync("/api/orders?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, r3.StatusCode);
        Assert.Equal("MISS", r3.Headers.GetValues("X-Cache").Single());
    }

    [Fact]
    public async Task CreateOrder_InsufficientStock_ReturnsConflictProblemDetails()
    {
        using var factory = new OrderFlowWebFactory();
        var client = factory.CreateClient();

        var customers = await client.GetFromJsonAsync<JsonElement>("/api/customers", JsonOpts);
        var custId = customers.EnumerateArray().First().GetProperty("id").GetInt32();
        var products = await client.GetFromJsonAsync<JsonElement>("/api/products", JsonOpts);
        var prodId = products.EnumerateArray().First().GetProperty("id").GetInt32();

        var resp = await client.PostAsJsonAsync("/api/orders", new
        {
            customerId = custId,
            notes = "Too many units",
            items = new[] { new { productId = prodId, quantity = 9999 } }
        });

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        Assert.Equal("application/problem+json", resp.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CreateOrder_InvalidPayload_ReturnsValidationBadRequest()
    {
        using var factory = new OrderFlowWebFactory();
        var client = factory.CreateClient();

        var resp = await client.PostAsJsonAsync("/api/orders", new
        {
            customerId = 0,
            notes = "Invalid",
            items = Array.Empty<object>()
        });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task MarkInvoicePaid_UpdatesOrderToInvoiced_AndRefreshesAnalytics()
    {
        using var factory = new OrderFlowWebFactory();
        var client = factory.CreateClient();

        // Warm analytics cache -> MISS then HIT
        var a1 = await client.GetAsync("/api/analytics/summary");
        Assert.Equal("MISS", a1.Headers.GetValues("X-Cache").Single());
        var a2 = await client.GetAsync("/api/analytics/summary");
        Assert.Equal("HIT", a2.Headers.GetValues("X-Cache").Single());
        var summaryBefore = await a2.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var pendingBefore = summaryBefore.GetProperty("pendingInvoicesCount").GetInt32();

        // Fetch pending invoice and mark paid
        var invPaged = await client.GetFromJsonAsync<JsonElement>("/api/invoices?status=Pending", JsonOpts);
        var firstInv = invPaged.GetProperty("items").EnumerateArray().First();
        var invId = firstInv.GetProperty("id").GetInt32();
        var orderId = firstInv.GetProperty("orderId").GetInt32();

        var payResp = await client.PostAsync($"/api/invoices/{invId}/pay", null);
        Assert.Equal(HttpStatusCode.OK, payResp.StatusCode);
        var paidInv = await payResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("Paid", paidInv.GetProperty("status").GetString());

        // Order status synced to Invoiced
        var orderBody = await client.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}", JsonOpts);
        Assert.Equal("Invoiced", orderBody.GetProperty("status").GetString());

        // Analytics cache invalidated and pending count decremented
        var a3 = await client.GetAsync("/api/analytics/summary");
        Assert.Equal("MISS", a3.Headers.GetValues("X-Cache").Single());
        var summaryAfter = await a3.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal(pendingBefore - 1, summaryAfter.GetProperty("pendingInvoicesCount").GetInt32());
    }
}
