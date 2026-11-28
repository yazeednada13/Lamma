using Lamma.Api;
using Lamma.Application;
using Lamma.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Strict DI checks (scope validation + build-time validation) everywhere except Production.
builder.Host.UseDefaultServiceProvider((context, options) =>
{
    var strict = !context.HostingEnvironment.IsProduction();
    options.ValidateScopes = strict;
    options.ValidateOnBuild = strict;
});

// 12.A1: no "Server: Kestrel" banner; JSON bodies are small, so cap them at 1 MB. Upload actions (product image,
// payment proof) raise their own limit with [RequestSizeLimit].
builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 1024 * 1024;
});

// 12.A5 (D-189): outside Development the logs are one JSON object per line (UTC), for the host's log collector.
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(o =>
    {
        o.UseUtcTimestamp = true;
        o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        o.IncludeScopes = false;
    });
}

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment())
    .AddApi(builder.Configuration);

var app = builder.Build();
app.UseLammaPipeline();
app.Run();

/// <summary>Entry point; partial so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
