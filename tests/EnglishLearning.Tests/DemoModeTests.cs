using System.Net;
using EnglishLearning.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace EnglishLearning.Tests;

public class DemoModeTests
{
    [Theory]
    [InlineData(false, "Development", "127.0.0.1", "localhost", false, false)]
    [InlineData(true, "Production", "127.0.0.1", "localhost", false, false)]
    [InlineData(true, "Development", "10.0.0.2", "localhost", false, false)]
    [InlineData(true, "Development", "127.0.0.1", "public.example", false, false)]
    [InlineData(true, "Development", "127.0.0.1", "localhost", true, false)]
    [InlineData(true, "Development", "127.0.0.1", "localhost", false, true)]
    [InlineData(true, "Development", "::1", "localhost", false, true)]
    public void AccessRequiresEnabledDevelopmentLocalRequest(bool enabled, string environment,
        string ip, string host, bool forwarded, bool expected)
    {
        var mode = Create(enabled, environment);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        context.Request.Host = new HostString(host, 5091);
        if (forwarded) context.Request.Headers["X-Forwarded-For"] = "10.0.0.2";
        Assert.Equal(expected, mode.Allows(context));
    }

    [Fact]
    public void AuthenticationAndResultsExistOnlyInTheOwningProcess()
    {
        var memory = new DemoMemory();
        var first = memory.Create();
        var second = memory.Create();
        Assert.NotEqual(first.Student.UserId, second.Student.UserId);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Null(new DemoMemory().Find(first.Token));
        memory.Remove(first.Token);
        Assert.Null(memory.Find(first.Token));
        Assert.NotNull(memory.Find(second.Token));
    }

    private static DemoMode Create(bool enabled, string environment)
        => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DemoMode:Enabled"] = enabled.ToString(),
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=research;User=test"
        }).Build(), new HostEnvironment { EnvironmentName = environment });

    private sealed class HostEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
