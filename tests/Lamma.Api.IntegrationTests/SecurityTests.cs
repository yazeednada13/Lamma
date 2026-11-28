using System.Net;
using System.Reflection;
using Lamma.Api.Controllers;
using Lamma.Api.IntegrationTests.Infrastructure;
using Lamma.Api.Pipeline;
using Lamma.Api.Security;
using Lamma.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Lamma.Api.IntegrationTests;

/// <summary>Phase 12-I hardening (12.A1–12.A4): endpoint access map, security headers, readiness, key persistence.</summary>
[Collection(ApiCollection.Name)]
public sealed class SecurityTests(LammaApiFactory factory)
{
    /// <summary>
    /// 12.A1: every action of the API, reads included, is classified. Business data needs a business, the admin area
    /// needs the admin role, and the anonymous set is fixed, so a new endpoint cannot be left open by mistake.
    /// </summary>
    [Fact]
    public void Every_endpoint_has_a_known_access_rule()
    {
        var actions = typeof(AuthController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(m => (Type: t, Method: m)))
            .Where(x => x.Method.GetCustomAttributes().OfType<HttpMethodAttribute>().Any())
            .ToList();
        Assert.True(actions.Count >= 100, $"expected the API's endpoints, found {actions.Count}");

        var anonymous = new List<string>();
        var unclassified = new List<string>();
        foreach (var (type, method) in actions)
        {
            var metadata = type.GetCustomAttributes(true).Concat(method.GetCustomAttributes(true)).ToList();
            var name = $"{type.Name}.{method.Name}";
            var policies = metadata.OfType<AuthorizeAttribute>().Select(a => a.Policy).ToList();
            if (metadata.OfType<AllowAnonymousAttribute>().Any())
            {
                anonymous.Add(name);
            }
            else if (policies.Contains(Policies.RequireBusiness) || policies.Contains(Policies.RequirePlatformAdmin))
            {
                // classified
            }
            else if (!type.Name.StartsWith("AuthController") && !type.Name.StartsWith("AccountController") && !type.Name.StartsWith("OnboardingController"))
            {
                unclassified.Add(name); // only the signed-in-without-business areas may rely on the fallback policy alone
            }
        }

        Assert.Empty(unclassified);
        Assert.Equal(
            new[]
            {
                "AuthController.Antiforgery", "AuthController.ForgotPassword", "AuthController.Login", "AuthController.Register",
                "AuthController.ResetPassword", "AuthController.SignUp", "PublicSignupController.Invitation", "PublicSignupController.SignUp",
            }.Order(),
            anonymous.Order());
    }

    [Fact]
    public async Task Admin_endpoints_refuse_an_owner_and_business_endpoints_refuse_the_admin()
    {
        var owner = await factory.OnboardedAsync();
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await owner.GetAsync("/api/v1/admin/dashboard")).StatusCode);

        var admin = await factory.AdminAsync();
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/orders")).StatusCode);
    }

    /// <summary>12.A2: the headers are on normal responses and on errors (401, 404).</summary>
    [Theory]
    [InlineData("/health")]
    [InlineData("/api/v1/account")]
    [InlineData("/api/v1/does-not-exist")]
    public async Task Security_headers_are_on_every_response(string url)
    {
        var response = await factory.NewSession().GetAsync(url);
        string Header(string name) => response.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : "";
        Assert.Equal("nosniff", Header("X-Content-Type-Options"));
        Assert.Equal("DENY", Header("X-Frame-Options"));
        Assert.Equal("strict-origin-when-cross-origin", Header("Referrer-Policy"));
        Assert.Contains("frame-ancestors 'none'", Header("Content-Security-Policy"));
        Assert.Contains("camera=()", Header("Permissions-Policy"));
    }

    /// <summary>12.A4: liveness never touches the database; readiness reports the database and hides details.</summary>
    [Fact]
    public async Task Readiness_follows_the_database_and_liveness_does_not()
    {
        var session = factory.NewSession();
        Assert.Equal("{\"status\":\"alive\"}", await (await session.GetAsync("/health")).Content.ReadAsStringAsync());
        var ready = await session.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal("{\"status\":\"ready\"}", await ready.Content.ReadAsStringAsync());

        using var down = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IDatabaseProbe>(new DownProbe())));
        var client = down.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var notReady = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, notReady.StatusCode);
        Assert.Equal("{\"status\":\"unavailable\"}", await notReady.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    /// <summary>
    /// 12.A3 (D-188): keys live in the configured folder, so a restarted or second instance reading the same folder can
    /// open what this one protected (auth cookies and CSRF tokens survive a restart).
    /// </summary>
    [Fact]
    public async Task Data_protection_keys_are_persisted_and_shared()
    {
        await factory.OnboardedAsync(); // a sign-in issues a cookie, so a key exists
        var protector = factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("lamma-test");
        var payload = protector.Protect("مرحبا");

        Assert.NotEmpty(Directory.GetFiles(factory.KeysPath, "key-*.xml"));
        var otherInstance = DataProtectionProvider.Create(new DirectoryInfo(factory.KeysPath), b => b.SetApplicationName("Lamma"));
        Assert.Equal("مرحبا", otherInstance.CreateProtector("lamma-test").Unprotect(payload));
    }

    /// <summary>12.A3: only listed proxies are trusted; with none listed the forwarded-headers middleware stays off.</summary>
    [Fact]
    public void Forwarded_headers_trust_only_the_listed_proxies()
    {
        Assert.False(new ForwardedHeadersSettings().Enabled);

        var settings = new ForwardedHeadersSettings { KnownProxies = ["10.0.0.4"], KnownNetworks = ["10.1.0.0/24"] };
        var options = new ForwardedHeadersOptions();
        settings.Apply(options);
        Assert.True(settings.Enabled);
        Assert.Equal([IPAddress.Parse("10.0.0.4")], options.KnownProxies);
        Assert.Single(options.KnownNetworks);
        Assert.Equal(1, options.ForwardLimit);
        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
    }

    /// <summary>12.A5: the request log uses the route pattern, so an invitation token in the URL never reaches the logs.</summary>
    [Fact]
    public void Request_log_uses_the_route_pattern_not_the_raw_path()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/public/invitations/SECRET-TOKEN";
        Assert.Equal("(no route)", RequestLoggingMiddleware.RouteOf(context));

        var pattern = RoutePatternFactory.Parse("api/v1/public/invitations/{token}");
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask, pattern, 0, EndpointMetadataCollection.Empty, "invitation"));
        Assert.Equal("api/v1/public/invitations/{token}", RequestLoggingMiddleware.RouteOf(context));
    }

    /// <summary>
    /// 12.A7: a signed-in request validates the security stamp but no longer re-issues the cookie on every response
    /// (that also forced no-store on everything). A password change still ends the other sessions at once.
    /// </summary>
    [Fact]
    public async Task Signed_in_requests_do_not_reissue_the_cookie_and_password_change_still_ends_other_sessions()
    {
        var session = await factory.OnboardedAsync();
        var account = await session.GetAsync("/api/v1/account");
        Assert.Equal(HttpStatusCode.OK, account.StatusCode);
        Assert.False(account.Headers.Contains("Set-Cookie"));
        Assert.False(account.Headers.CacheControl?.NoStore ?? false);

        var email = (await session.GetJsonAsync("/api/v1/account")).GetProperty("email").GetString()!;
        var other = factory.NewSession();
        Assert.Equal(HttpStatusCode.OK, (await other.LoginAsync(email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync("/api/v1/account")).StatusCode);

        await session.RefreshTokenAsync();
        var changed = await session.PostAsync("/api/v1/account/change-password", new { currentPassword = ApiSession.DefaultPassword, newPassword = "newpass123" });
        Assert.True(changed.IsSuccessStatusCode, $"change-password answered {(int)changed.StatusCode}");
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/v1/account")).StatusCode);
    }

    private sealed class DownProbe : IDatabaseProbe
    {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
