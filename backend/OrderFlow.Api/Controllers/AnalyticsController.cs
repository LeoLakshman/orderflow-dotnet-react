using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.Api.DTOs;
using OrderFlow.Api.Services;

namespace OrderFlow.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalyticsController : ControllerBase
{
    private readonly IOrderService _orderService;

    public AnalyticsController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AnalyticsSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var result = await _orderService.GetAnalyticsSummaryAsync(cancellationToken);
        sw.Stop();

        Response.Headers["X-Cache"] = result.CacheHit ? "HIT" : "MISS";
        Response.Headers["X-Response-Time-Ms"] = sw.Elapsed.TotalMilliseconds.ToString("F2");
        return Ok(result.Data);
    }
}
