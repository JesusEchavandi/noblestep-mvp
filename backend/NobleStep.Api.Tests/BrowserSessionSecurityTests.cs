using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using NobleStep.Api.Services;

namespace NobleStep.Api.Tests;

public class BrowserSessionSecurityTests
{
    private static BrowserSessionSecurity Create(string environment = "Production")
    {
        var host = new Mock<IWebHostEnvironment>();
        host.SetupGet(x => x.EnvironmentName).Returns(environment);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Cors:AllowedOrigins"] = "https://shop.example,https://admin.example" }).Build();
        return new(config, host.Object, Mock.Of<IAntiforgery>());
    }

    [Theory]
    [InlineData("https://shop.example", true)]
    [InlineData("https://admin.example", true)]
    [InlineData("https://shop.example.evil.test", false)]
    [InlineData("http://shop.example", false)]
    [InlineData("null", false)]
    [InlineData("", false)]
    [InlineData("https://shop.example/path", false)]
    public void Production_OnlyExactHttpsOrigins(string origin, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Origin = origin;
        Assert.Equal(expected, Create().IsAllowedOrigin(context.Request));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Production_UsesSecureHostOnlyHttpOnlyCookies_AndSameDeletionScope(bool customer)
    {
        var context = new DefaultHttpContext();
        var security = Create();
        security.Write(context, customer, "test-only", DateTime.UtcNow.AddHours(1));
        var header = context.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        Assert.StartsWith("__host-ns-", header);
        Assert.Contains("secure", header);
        Assert.Contains("httponly", header);
        Assert.Contains("samesite=none", header);
        Assert.Contains("path=/", header);
        Assert.DoesNotContain("domain=", header);
        context.Response.Headers.SetCookie = default;
        security.Clear(context, customer);
        Assert.StartsWith(security.CookieName(customer).ToLowerInvariant() + "=;", context.Response.Headers.SetCookie.ToString().ToLowerInvariant());
    }

    [Theory]
    [InlineData("GET", "same-origin", "https", "shop.example", true)]
    [InlineData("GET", "cross-site", "https", "shop.example", false)]
    [InlineData("GET", "same-origin", "https", "evil.example", false)]
    [InlineData("POST", "same-origin", "https", "shop.example", false)]
    public void Production_SameOriginGetWithoutOriginHeader_RequiresSecFetchSiteAndAllowedHost(
        string method, string secFetchSite, string scheme, string host, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        context.Request.Headers["Sec-Fetch-Site"] = secFetchSite;

        Assert.Equal(expected, Create().IsAllowedOrigin(context.Request));
    }
}
