using System.Threading.RateLimiting;
using Lamma.Api.ErrorHandling;
using Lamma.Api.Pipeline;
using Lamma.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Lamma.Api;

/// <summary>HTTP-layer registrations and the request pipeline (composition root).</summary>
public static class DependencyInjection
{
    public const string CorsPolicy = "lamma-frontend";

    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers(o =>
            {
                o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true; // FluentValidation owns validation
                o.Filters.Add<AntiforgeryAndOriginFilter>();
                o.Filters.Add<ValidationActionFilter>();
                o.Filters.Add<ReadOnlySubscriptionFilter>(); // D-162, D-176
            })
            .ConfigureApiBehaviorOptions(o =>
                o.InvalidModelStateResponseFactory = ctx => Problems.Result(ctx.HttpContext, 400, "request.malformed", Problems.DefaultDetail(400)));

        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            // Status-code-only responses (unknown route, 405, ...) get the same shape as our errors.
            var status = ctx.ProblemDetails.Status ?? ctx.HttpContext.Response.StatusCode;
            ctx.ProblemDetails.Extensions.TryAdd("code", $"http.{status}");
            ctx.ProblemDetails.Extensions.TryAdd("traceId", System.Diagnostics.Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier);
            ctx.ProblemDetails.Title = Problems.TitleFor(status);
            ctx.ProblemDetails.Detail ??= Problems.DefaultDetail(status);
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddAuthSecurity(configuration);
        services.AddLammaRateLimiting(configuration);
        services.AddOptions<RegistrationOptions>().Bind(configuration.GetSection(RegistrationOptions.SectionName));
        services.AddHardening(configuration); // 12.A2–12.A4: keys, proxy, health checks
        services.AddOpenApi();
        return services;
    }

    public static WebApplication UseLammaPipeline(this WebApplication app)
    {
        app.UseMiddleware<SecurityHeadersMiddleware>(); // first, so errors carry the headers too (12.A2)
        if (app.Services.GetRequiredService<IConfiguration>().GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>()?.Enabled == true)
        {
            app.UseForwardedHeaders(); // before HTTPS redirection and the per-IP rate limits (12.A3)
        }

        app.UseExceptionHandler();
        app.UseStatusCodePages();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseRouting();
        app.UseCors(CorsPolicy);
        app.UseAuthentication();
        app.UseMiddleware<CurrentBusinessMiddleware>();
        app.UseRateLimiter();
        app.UseAuthorization();

        app.MapControllers();
        app.MapHealth();
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
        }

        return app;
    }

    private static IServiceCollection AddAuthSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "lamma.auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            o.SlidingExpiration = true;

            // 12.A7: the security stamp is still checked on every request (a password change ends other sessions at
            // once), but a passing check must not re-issue the cookie: that sent Set-Cookie on every response and made
            // the cookie handler mark every response no-store (images were never cached). Sliding renewal is separate.
            var validate = o.Events.OnValidatePrincipal;
            o.Events.OnValidatePrincipal = async ctx =>
            {
                await validate(ctx);
                if (ctx.Principal is not null)
                {
                    ctx.ShouldRenew = false;
                }
            };
            o.Events.OnRedirectToLogin = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            o.Events.OnRedirectToAccessDenied = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.RequireBusiness, p => p.RequireAuthenticatedUser().AddRequirements(new BusinessRequirement()))
            .AddPolicy(Policies.RequirePlatformAdmin, p => p.RequireAuthenticatedUser().AddRequirements(new PlatformAdminRequirement()));
        services.AddScoped<IAuthorizationHandler, BusinessRequirementHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformAdminRequirementHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthorizationResultHandler>();

        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-XSRF-TOKEN";
            o.Cookie.Name = "lamma.xsrf";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddOptions<OriginOptions>().Bind(configuration.GetSection("App"));
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<OriginOptions>>((cors, origins) =>
            cors.AddPolicy(CorsPolicy, p => p
                .WithOrigins(origins.Value.AllowedOrigins)
                .AllowCredentials()
                .WithHeaders("Content-Type", "X-XSRF-TOKEN", "Idempotency-Key")
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")));
        return services;
    }

    private static IServiceCollection AddLammaRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitingOptions>().Bind(configuration.GetSection(RateLimitingOptions.SectionName));
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (ctx, _) => new ValueTask(Problems.WriteAsync(ctx.HttpContext, 429, "rate_limited", Problems.DefaultDetail(429)));
            o.AddPolicy(RateLimitingOptions.LoginPolicy, ctx => PerIp(ctx, opts => opts.LoginPermitsPerMinute));
            o.AddPolicy(RateLimitingOptions.SensitivePolicy, ctx => PerIp(ctx, opts => opts.SensitivePermitsPerMinute));
            o.AddPolicy(RateLimitingOptions.PublicSignupPolicy, ctx => PerIp(ctx, opts => opts.PublicSignupPermitsPerMinute));
        });
        return services;
    }

    private static RateLimitPartition<string> PerIp(HttpContext context, Func<RateLimitingOptions, int> permits)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
        var key = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, permits(options)),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }
}
