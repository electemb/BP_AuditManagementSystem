using System.Net;
using System.Threading.RateLimiting;
using Crm.Administration.Endpoints;
using Crm.Administration.Infrastructure;
using Crm.Auditors.Endpoints;
using Crm.Scheduling.Endpoints;
using Crm.Auditors.Infrastructure;
using Crm.Scheduling.Infrastructure;
using Crm.Clients.Endpoints;
using Crm.Clients.Infrastructure;
using Crm.Identity.Endpoints;
using Crm.Identity.Infrastructure;
using Crm.Infrastructure.Common;
using Crm.Portals.Endpoints;
using Crm.Portals.Infrastructure;
using Crm.Web.Common;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddCrmWebCommon();
builder.Services.AddCrmInfrastructureCommon(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddPortalsModule(builder.Configuration);
builder.Services.AddClientsModule(builder.Configuration);
builder.Services.AddAuditorsModule(builder.Configuration);
builder.Services.AddSchedulingModule(builder.Configuration);
builder.Services.AddAdministrationModule(builder.Configuration);

// The web application calls this API from its server and passes the browser's address in
// X-Forwarded-For. Only the proxies listed in configuration are believed.
builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
    }
});

// Slows down password guessing from one address, on top of per-account lockout.
var authPermitsPerMinute = builder.Configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 20);
var publicFormPermitsPerMinute = builder.Configuration.GetValue("RateLimiting:PublicFormPermitsPerMinute", 30);
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddPolicy(IdentityEndpoints.AuthRateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitsPerMinute, Window = TimeSpan.FromMinutes(1) }));

    // Forms reached from a link, by people with no account.
    limiter.AddPolicy(RateLimitPolicies.PublicForms, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = publicFormPermitsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler(new ExceptionHandlerOptions { StatusCodeSelector = _ => StatusCodes.Status500InternalServerError });
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi().AllowAnonymous();
app.MapHealthChecks("/health").AllowAnonymous();
var v1 = app.MapGroup("/api/v1");
v1.MapIdentityEndpoints();
v1.MapClientsEndpoints();
v1.MapPortalsEndpoints();
v1.MapAuditorsEndpoints();
v1.MapSchedulingEndpoints();
v1.MapAdministrationEndpoints();

var applyMigrations = app.Configuration.GetValue("Database:MigrateOnStartup", false);
await app.Services.InitialiseSharedInfrastructureAsync(applyMigrations);
await app.Services.InitialiseIdentityModuleAsync(applyMigrations);
await app.Services.InitialisePortalsModuleAsync(applyMigrations);
await app.Services.InitialiseClientsModuleAsync(applyMigrations);
await app.Services.InitialiseAuditorsModuleAsync(applyMigrations);
await app.Services.InitialiseSchedulingModuleAsync(applyMigrations);
await app.Services.InitialiseAdministrationModuleAsync(applyMigrations);

await app.RunAsync();

/// <summary>Entry point, exposed so integration tests can host the API in memory.</summary>
public partial class Program;
