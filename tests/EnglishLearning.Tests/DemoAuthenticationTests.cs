using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EnglishLearning.Tests;

public class DemoAuthenticationTests
{
    [Fact]
    public async Task DisabledDemoAndNormalAuthenticationRemainIndependent()
    {
        using var root = new CustomWebApplicationFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
                options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
                options.DefaultForbidScheme = IdentityConstants.ApplicationScheme;
            })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (var scope = factory.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            Assert.True((await roles.CreateAsync(new IdentityRole("Student"))).Succeeded);
        }

        var loginHtml = await client.GetStringAsync("/Account/Login");
        Assert.DoesNotContain("Quick Demo Login", loginHtml);
        var disabled = await client.PostAsync("/Account/QuickDemoLogin", Form(Token(loginHtml)));
        Assert.Equal(HttpStatusCode.NotFound, disabled.StatusCode);

        var email = Guid.NewGuid().ToString("N") + "@ulearn.invalid";
        var password = Guid.NewGuid().ToString("N") + "Aa1";
        var registerHtml = await client.GetStringAsync("/Account/Register");
        var registration = await client.PostAsync("/Account/Register", Form(Token(registerHtml),
            ("Email", email), ("Password", password), ("ConfirmPassword", password),
            ("DisplayName", "Isolated test student"), ("CurrentGrade", "6")));
        Assert.Equal(HttpStatusCode.Redirect, registration.StatusCode);
        Assert.Equal("/Dashboard", registration.Headers.Location?.ToString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Admin")).StatusCode);

        var profile = await client.GetStringAsync("/Account/Profile");
        Assert.Equal(HttpStatusCode.Redirect,
            (await client.PostAsync("/Account/Logout", Form(Token(profile)))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Dashboard")).StatusCode);

        loginHtml = await client.GetStringAsync("/Account/Login");
        var login = await client.PostAsync("/Account/Login", Form(Token(loginHtml), ("Email", email), ("Password", password)));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
    }

    private static string Token(string html) => WebUtility.HtmlDecode(
        Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);

    private static FormUrlEncodedContent Form(string token, params (string Key, string Value)[] values)
        => new(values.Select(value => new KeyValuePair<string, string>(value.Key, value.Value))
            .Append(new KeyValuePair<string, string>("__RequestVerificationToken", token)));
}
