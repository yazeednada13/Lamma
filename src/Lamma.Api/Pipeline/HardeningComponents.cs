using System.Net;
using Lamma.Application.Common;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Lamma.Api.Pipeline;

/// <summary>
/// 12.A2: security response headers on every response, errors included. The API serves JSON and private files only,
/// so its CSP allows nothing to load or frame it; the frontend's own CSP is set by its host (12-II).
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["X-Frame-Options"] = "DENY";
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            headers["Cross-Origin-Resource-Policy"] = "same-site";
            return Task.CompletedTask;
        });
        return next(context);
    }
}

/// <summary>"DataProtection" section (12.A3, D-188). With a keys folder, sign-ins and CSRF tokens survive restarts and are
/// shared by every instance that points at the same folder.</summary>
public sealed class DataProtectionSettings
{
    public const string SectionName = "DataProtection";

    /// <summary>A folder on persistent disk, outside the web root. Empty = the framework default (fine for Development).</summary>
    public string? KeysPath { get; set; }
}

/// <summary>"ForwardedHeaders" section (12.A3): the reverse proxies whose X-Forwarded-For/Proto are trusted.</summary>
public sealed class ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>Proxy IP addresses, e.g. "10.0.0.4".</summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>Proxy networks in CIDR form, e.g. "10.0.0.0/24".</summary>
    public string[] KnownNetworks { get; set; } = [];

    public bool Enabled => KnownProxies.Length > 0 || KnownNetworks.Length > 0;

    /// <summary>
    /// Builds the options from this section. Only the listed proxies are trusted: with an empty list the middleware is not
    /// used at all (an empty list would otherwise trust any client's X-Forwarded-For and break per-IP rate limits).
    /// </summary>
    public void Apply(ForwardedHeadersOptions options)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownNetworks.Clear();
        foreach (var proxy in KnownProxies)
        {
            options.KnownProxies.Add(IPAddress.Parse(proxy.Trim()));
        }

        foreach (var network in KnownNetworks)
        {
            var parts = network.Trim().Split('/');
            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse(parts[0]), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)));
        }
    }
}

/// <summary>12.A4: readiness = the database answers. Liveness (<c>/health</c>) runs no checks at all.</summary>
public sealed class DatabaseHealthCheck(IDatabaseProbe probe) : IHealthCheck
{
    public const string ReadyTag = "ready";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => await probe.CanConnectAsync(cancellationToken) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
}

public static class HardeningSetup
{
    public static IServiceCollection AddHardening(this IServiceCollection services, IConfiguration configuration)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName("Lamma");
        var keysPath = configuration.GetSection(DataProtectionSettings.SectionName).Get<DataProtectionSettings>()?.KeysPath;
        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        var forwarded = configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>() ?? new ForwardedHeadersSettings();
        services.Configure<ForwardedHeadersOptions>(forwarded.Apply);

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: [DatabaseHealthCheck.ReadyTag]);
        return services;
    }

    /// <summary>Liveness and readiness. Neither shows details to anonymous callers.</summary>
    public static void MapHealth(this WebApplication app)
    {
        app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = WriteStatus("alive") }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = c => c.Tags.Contains(DatabaseHealthCheck.ReadyTag),
            ResponseWriter = WriteStatus("ready"),
        }).AllowAnonymous();
    }

    private static Func<HttpContext, HealthReport, Task> WriteStatus(string healthy)
        => (context, report) =>
        {
            context.Response.ContentType = "application/json";
            context.Response.Headers.CacheControl = "no-store";
            var status = report.Status == HealthStatus.Healthy ? healthy : "unavailable";
            return context.Response.WriteAsync($"{{\"status\":\"{status}\"}}");
        };
}
