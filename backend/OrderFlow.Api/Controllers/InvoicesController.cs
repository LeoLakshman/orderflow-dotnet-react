using Microsoft.AspNetCore.Mvc;
using OrderFlow.Api.DTOs;
using OrderFlow.Api.Services;

namespace OrderFlow.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InvoicesController : ControllerBase
{
    private readonly IOrderService _orderService;

    public InvoicesController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<InvoiceDto>>> GetInvoices(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _orderService.GetInvoicesAsync(status, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<InvoiceDto>> MarkPaid(int id, CancellationToken cancellationToken)
    {
        var updated = await _orderService.MarkInvoicePaidAsync(id, cancellationToken);
        return Ok(updated);
    }
}
