using Microsoft.AspNetCore.Mvc;
using OrderFlow.Api.DTOs;
using OrderFlow.Api.Services;

namespace OrderFlow.Api.Controllers;

[ApiController]
[Route("api")]
public class CatalogController : ControllerBase
{
    private readonly IOrderService _orderService;

    public CatalogController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet("customers")]
    public async Task<ActionResult<IReadOnlyList<CustomerDto>>> GetCustomers(CancellationToken cancellationToken)
    {
        return Ok(await _orderService.GetCustomersAsync(cancellationToken));
    }

    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> GetProducts(CancellationToken cancellationToken)
    {
        return Ok(await _orderService.GetProductsAsync(cancellationToken));
    }
}
