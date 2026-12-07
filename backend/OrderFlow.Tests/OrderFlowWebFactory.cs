using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace OrderFlow.Tests;

public class OrderFlowWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _sqliteDbPath = Path.Combine(
        Path.GetTempPath(),
        $"orderflow_test_{Guid.NewGuid():N}.db"
    );

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("USE_SQLITE", "true");
        builder.UseSetting("SQLITE_PATH", _sqliteDbPath);
        builder.UseSetting("REDIS_CONNECTION", "");
        builder.UseSetting("CACHE_TTL_SECONDS", "60");
    }

    public new void Dispose()
    {
        base.Dispose();
        try
        {
            if (File.Exists(_sqliteDbPath))
            {
                File.Delete(_sqliteDbPath);
            }
        }
        catch
        {
            // Ignore cleanup lock in temp folder
        }
    }
}
