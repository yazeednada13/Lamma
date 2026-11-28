using Lamma.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lamma.Infrastructure.Services;

/// <summary>"App" configuration section.</summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>Base URL of the React app, used for links in emails (e.g. https://localhost:5173).</summary>
    public string FrontendBaseUrl { get; set; } = string.Empty;

    /// <summary>Browser origins allowed to call the API (CORS and the Origin check).</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

internal sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

internal sealed class AppLinks(IOptions<AppOptions> options) : IAppLinks
{
    public string PasswordReset(string email, string token)
        => $"{Base}/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

    public string Register(string token) => $"{Base}/register?token={Uri.EscapeDataString(token)}";

    public string Login() => $"{Base}/login";

    public string Home() => $"{Base}/";

    public string Subscription() => $"{Base}/subscription";

    public string AdminPayments() => $"{Base}/admin/payments";

    private string Base => options.Value.FrontendBaseUrl.TrimEnd('/');
}


/// <summary>
/// 12.A4: the readiness probe. Opens the database with a short timeout and never throws; a fresh scope per call keeps
/// it independent of the request's unit of work.
/// </summary>
internal sealed class DatabaseProbe(IServiceScopeFactory scopes) : IDatabaseProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<Persistence.LammaDbContext>();
            return await db.Database.CanConnectAsync(timeout.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
