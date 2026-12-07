using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.Api.DTOs;
using OrderFlow.Api.Services;

namespace OrderFlow.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IValidator<CreateOrderRequest> _createValidator;
    private readonly IValidator<UpdateOrderStatusRequest> _statusValidator;

    public OrdersController(
        IOrderService orderService,
        IValidator<CreateOrderRequest> createValidator,
        IValidator<UpdateOrderStatusRequest> statusValidator)
    {
        _orderService = orderService;
        _createValidator = createValidator;
        _statusValidator = statusValidator;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetOrders(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var result = await _orderService.GetOrdersAsync(search, status, page, pageSize, cancellationToken);
        sw.Stop();

        Response.Headers["X-Cache"] = result.CacheHit ? "HIT" : "MISS";
        Response.Headers["X-Response-Time-Ms"] = sw.Elapsed.TotalMilliseconds.ToString("F2");
        return Ok(result.Data);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDto>> GetOrderById(int id, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var result = await _orderService.GetOrderByIdAsync(id, cancellationToken);
        sw.Stop();

        Response.Headers["X-Cache"] = result.CacheHit ? "HIT" : "MISS";
        Response.Headers["X-Response-Time-Ms"] = sw.Elapsed.TotalMilliseconds.ToString("F2");
        return Ok(result.Data);
    }

    [HttpPost]
    public async Task<ActionResult<OrderDto>> CreateOrder(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var err in validation.Errors)
            {
                ModelState.AddModelError(err.PropertyName, err.ErrorMessage);
            }
            return ValidationProblem(ModelState);
        }

        var created = await _orderService.CreateOrderAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetOrderById), new { id = created.Id }, created);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<OrderDto>> UpdateStatus(
        int id,
        [FromBody] UpdateOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await _statusValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var err in validation.Errors)
            {
                ModelState.AddModelError(err.PropertyName, err.ErrorMessage);
            }
            return ValidationProblem(ModelState);
        }

        var updated = await _orderService.UpdateOrderStatusAsync(id, request.Status, cancellationToken);
        return Ok(updated);
    }
}
