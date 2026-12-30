using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace TeleNexus.Api.Deployment;

/// <summary>Deployment-only controls; never returned as raw configuration.</summary>
public sealed record DeploymentSecurity(
    bool IsDevelopment,
    bool LocalPasswordLoginEnabled,
    bool EnableHsts,
    IPAddress? TrustedProxy)
{
    public const string AuthenticationRatePolicy = "authentication-ip";

    public static DeploymentSecurity Configure(WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        var config = builder.Configuration;
        var proxyText = config["Deployment:TrustedProxy"];
        IPAddress? proxy = null;
        if (!string.IsNullOrWhiteSpace(proxyText) &&
            (!IPAddress.TryParse(proxyText, out proxy) ||
             proxy.Equals(IPAddress.Any) || proxy.Equals(IPAddress.IPv6Any)))
        {
            throw new InvalidOperationException("Deployment:TrustedProxy must be a specific proxy IP address.");
        }

        // The automatic hosting option is deliberately not supported: only the
        // explicitly configured peer is trusted, not arbitrary forwarded headers.
        if (!development && string.Equals(
            Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED"),
            "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Use Deployment:TrustedProxy instead of automatic forwarded headers.");
        }

        var settings = new DeploymentSecurity(
            development,
            development || config.GetValue<bool>("Authentication:AllowLocalPasswordLogin"),
            !development && config.GetValue<bool>("Deployment:EnableHsts"),
            proxy);

        builder.Services.AddSingleton(settings);
        builder.Services.AddProblemDetails();

        if (proxy is not null)
        {
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
                options.KnownProxies.Add(proxy);
            });
        }

        builder.Services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(30);
            options.IncludeSubDomains = false;
            options.Preload = false;
        });

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthenticationRatePolicy, context =>
            {
                // Development regression scripts deliberately make many requests.
                if (development) return RateLimitPartition.GetNoLimiter("development");

                var address = context.Connection.RemoteIpAddress;
                if (address?.IsIPv4MappedToIPv6 == true) address = address.MapToIPv4();
                var key = address?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
        });

        return settings;
    }

    public void Apply(WebApplication app)
    {
        if (TrustedProxy is not null) app.UseForwardedHeaders();

        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                if (context.Request.Path.StartsWithSegments("/api"))
                    headers["Cache-Control"] = "no-store";
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                if (!IsDevelopment)
                {
                    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                    // Leaflet and React charts use inline styles. The default tile
                    // provider is the only external image origin allowed here.
                    headers["Content-Security-Policy"] =
                        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
                        "img-src 'self' data: blob: https://tile.openstreetmap.org; " +
                        "connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";
                }
                return Task.CompletedTask;
            });

            // Do not redirect submitted credentials. Reject cleartext before
            // authentication, model binding or the static application.
            if (!IsDevelopment && !context.Request.IsHttps)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { message = "HTTPS is required." });
                return;
            }

            await next(context);
        });

        if (!IsDevelopment) app.UseExceptionHandler();
        if (EnableHsts) app.UseHsts();
    }
}
