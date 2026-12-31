using Aurum.Api;
using Aurum.Api.Auth;
using Aurum.Api.Health;
using Aurum.Api.Hubs;
using Aurum.App.Application.Explanations;
using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Pricing.Realtime;
using Aurum.App.Logging;
using Aurum.App.ServiceRegistration;
using Aurum.App.SharedKernel.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Serilog;
using StackExchange.Redis;

// Registrations live in Aurum.App.ServiceRegistration, one method per area, called here in order.
// Only the ones that name a type in this project stay in this file (D-39).

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, config) => config
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddControllers();

// The only clock for every timestamp the app writes (D-7).
builder.Services.AddSingleton(TimeProvider.System);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
}

builder.Services.AddAurumData(connectionString);

var redisConnectionString = builder.Configuration["Redis:ConnectionString"];
if (string.IsNullOrWhiteSpace(redisConnectionString))
{
    throw new InvalidOperationException("Redis:ConnectionString is not configured.");
}

builder.Services.AddAurumRedis(redisConnectionString);

builder.Services.AddAurumAuthServices();
Program.AddSessionAuthentication(builder.Services);

builder.Services.AddAurumCqrs();

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IRequestContextAccessor, HttpRequestContextAccessor>();
builder.Services.AddAurumAppLogging();

builder.Services.AddAurumPricing();
builder.Services.AddAurumMacro();
builder.Services.AddAurumNews();
builder.Services.AddAurumOllama();
builder.Services.AddAurumPastMoves();
builder.Services.AddAurumExplanations();

// ── Health ────────────────────────────────────────────────────────────────────────────────────

// /health is liveness; /health/ready checks dependencies, selected by the "ready" tag.
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: ["ready"])
    // The app's own multiplexer, so the check tests the connection the app uses, not a second one.
    .AddRedis(sp => sp.GetRequiredService<IConnectionMultiplexer>(), name: "redis", tags: ["ready"])
    // Degraded, not Unhealthy, when the explanation worker has stopped on a bug.
    .AddCheck<ExplanationWorkerHealthCheck>("explanations", tags: ["ready"]);

// ── SignalR ───────────────────────────────────────────────────────────────────────────
builder.Services.AddSignalR();
builder.Services.AddSingleton<IPriceBroadcaster, SignalRPriceBroadcaster>();
builder.Services.AddSingleton<IExplanationBroadcaster, SignalRExplanationBroadcaster>();

// ── CORS ──────────────────────────────────────────────────────────────────────────────────────
// Only the Expo dev server calls from another address. In production the web container passes
// /api and /hubs on from the browser's own address, so no CORS is needed (D-41).
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
        .WithOrigins("http://localhost:8081")
        .AllowAnyHeader()
        .AllowAnyMethod()
        // The SignalR browser client sends credentials by default, and its connect call fails without this.
        .AllowCredentials()));
}

var app = builder.Build();

app.UseSerilogRequestLogging();

// The UI is static files, not an endpoint: after UseAuthorization the sign-in fallback policy would block it.
if (app.Environment.IsDevelopment())
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Aurum API v1"));

// Before authentication: a browser's preflight request (an OPTIONS check sent before the real call)
// carries no token, and would otherwise get a 401.
if (app.Environment.IsDevelopment())
    app.UseCors();

// After the request log, so a 401 or 403 is still logged; before the endpoints, which it protects.
app.UseAuthentication();
app.UseAuthorization();

// The document must load before anyone can sign in through Swagger.
if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();

// Signed in like everything else (D-31). A browser sends the token as ?access_token=, which the
// Session handler accepts on /hubs/* only.
app.MapHub<PriceHub>("/hubs/price");
app.MapControllers();
app.MapHealthChecks("/health", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

await DatabaseMigrator.MigrateAsync(app.Services);

app.Run();

/// <summary>
/// Declared so <c>WebApplicationFactory</c> can find the entry point, and so
/// <see cref="AddSessionAuthentication"/> is reachable from tests; a local function would not be.
/// </summary>
public partial class Program
{
    /// <summary>
    /// The <c>Session</c> scheme and the access rules. A new endpoint is closed unless opened on purpose:
    /// it needs sign-in unless marked <c>[AllowAnonymous]</c>, and refuses a user who hasn't finished
    /// first-login setup unless marked <see cref="AllowDuringSetupAttribute"/>. A method so the auth
    /// tests drive this setup, not a copy of it.
    /// </summary>
    internal static void AddSessionAuthentication(IServiceCollection services)
    {
        services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
                SessionAuthenticationHandler.SchemeName, configureOptions: null);

        var signedIn = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(SetupAllowsThis)
            .Build();

        // Both, not the fallback alone: the fallback covers only endpoints with no [Authorize], and
        // every controller and the hub have one, which uses the default policy.
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(signedIn)
            .SetFallbackPolicy(signedIn)
            .AddPolicy(AuthConstants.AdminPolicy, p => p.RequireRole(UserRoles.Admin).RequireAssertion(SetupAllowsThis));
    }

    // The resource is the HttpContext when the authorization middleware checks an endpoint.
    private static bool SetupAllowsThis(AuthorizationHandlerContext context) =>
        !context.User.HasClaim(c => c.Type == SessionAuthenticationHandler.SetupPendingClaim)
        || (context.Resource is HttpContext http
            && http.GetEndpoint()?.Metadata.GetMetadata<AllowDuringSetupAttribute>() is not null);
}
