using System.Net;
namespace EnglishLearning.Web.Services;
public sealed class DemoMode(IConfiguration configuration, IWebHostEnvironment environment)
{
    // Startup selects authentication and write guards together; changing modes needs a restart.
    public bool Enabled { get; } = configuration.GetValue<bool>("DemoMode:Enabled");
    public bool Allows(HttpContext context) => Enabled && environment.IsDevelopment()
        && context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
        && context.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]"
        && !context.Request.Headers.Keys.Any(key => key.Equals("Forwarded", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("X-Forwarded-", StringComparison.OrdinalIgnoreCase)
            || key.Equals("X-Original-Host", StringComparison.OrdinalIgnoreCase));
}
