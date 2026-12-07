using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Api.Data;
using OrderFlow.Api.Middleware;
using OrderFlow.Api.Services;
using OrderFlow.Api.Validators;

var builder = WebApplication.CreateBuilder(args);

bool IsSqliteEnabled(IConfiguration cfg) =>
    string.Equals(cfg["USE_SQLITE"] ?? Environment.GetEnvironmentVariable("USE_SQLITE"), "true", StringComparison.OrdinalIgnoreCase);

builder.Services.AddDbContext<OrderFlowDbContext>((sp, options) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    if (IsSqliteEnabled(cfg))
    {
        var sqlitePath = cfg["SQLITE_PATH"] ?? Environment.GetEnvironmentVariable("SQLITE_PATH") ?? "orderflow.db";
        options.UseSqlite($"Data Source={sqlitePath}");
    }
    else
    {
        var sqlServerConn = cfg["SQLSERVER_CONNECTION"]
            ?? cfg.GetConnectionString("DefaultConnection")
            ?? Environment.GetEnvironmentVariable("SQLSERVER_CONNECTION")
            ?? "Server=localhost,1433;Database=OrderFlowDb;User Id=sa;Password=OrderFlow@2026!;TrustServerCertificate=True;";
        options.UseSqlServer(sqlServerConn, sql => sql.EnableRetryOnFailure(3));
    }
});

var redisConnection = builder.Configuration["REDIS_CONNECTION"]
    ?? Environment.GetEnvironmentVariable("REDIS_CONNECTION");

if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = "OrderFlow:";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddSingleton<ICacheService, CacheService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateOrderRequestValidator>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "OrderFlow Enterprise Orders & Billing API",
        Version = "v1",
        Description = "ASP.NET Core 8 Web API with EF Core (SQL Server / SQLite fallback) and Redis read-through caching."
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCors", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("X-Cache", "X-Response-Time-Ms"));
});

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseCors("FrontendCors");

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.MapGet("/health", async (OrderFlowDbContext db, ICacheService cache, IConfiguration cfg, CancellationToken ct) =>
{
    var dbOk = await db.Database.CanConnectAsync(ct);
    var cacheOk = await cache.HealthCheckAsync(ct);
    return Results.Ok(new
    {
        status = dbOk ? "healthy" : "unhealthy",
        database = dbOk ? "up" : "down",
        cache = cacheOk ? "up" : "degraded",
        provider = IsSqliteEnabled(cfg) ? "sqlite" : "sqlserver",
        timestamp = DateTimeOffset.UtcNow
    });
});

// Initialize schema & seed data on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderFlowDbContext>();
    if (IsSqliteEnabled(app.Configuration))
    {
        await db.Database.EnsureCreatedAsync();
    }
    else
    {
        await db.Database.MigrateAsync();
    }
    await DbSeeder.SeedAsync(db);
}

app.Run();

public partial class Program { }
