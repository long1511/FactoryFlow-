using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FactoryFlow.Api.Auth;
using FactoryFlow.Api.Common;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Features;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Do not advertise the server stack (ZAP finding FF-SEC-04).
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

// The API sits behind the Next.js proxy / ingress: take the client IP from X-Forwarded-For, but only the
// entry added by our own proxy (ForwardLimit = 1), so a spoofed header cannot dodge the login rate limit.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
    foreach (var cidr in config.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "127.0.0.0/8"])
        o.KnownNetworks.Add(Microsoft.AspNetCore.HttpOverrides.IPNetwork.Parse(cidr));
});

// Database: PostgreSQL in Docker/production, SQLite for quick local runs.
var connection = config.GetConnectionString("Default") ?? "Data Source=factoryflow.db";
var usePostgres = connection.Contains("Host=", StringComparison.OrdinalIgnoreCase);
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (usePostgres) o.UseNpgsql(connection);
    else o.UseSqlite(connection);
});

// Cache: Redis when configured, in-memory otherwise (same IDistributedCache interface).
var redis = config.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redis)) builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redis);
else builder.Services.AddDistributedMemoryCache();

var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32) throw new InvalidOperationException("Jwt:Key must be at least 32 characters");
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<DashboardCache>();
builder.Services.AddScoped<MaterialService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<ProductionOrderService>();
builder.Services.AddScoped<DashboardService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = jwt.SigningKey(),
        ClockSkew = TimeSpan.FromSeconds(30),
    });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(config.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:3000"]).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.Use(async (ctx, next) =>
{
    // Defence in depth for API responses (JSON, never framed, never cached when they carry tokens or data).
    // Set in OnStarting: the exception handler clears headers before writing ProblemDetails (finding FF-SEC-07).
    ctx.Response.OnStarting(() =>
    {
        var h = ctx.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        h["Cache-Control"] = "no-store";
        return Task.CompletedTask;
    });
    await next();
});
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

// `--migrate-only`: apply migrations + seed, then exit. Used by the Kubernetes migration Job so that
// several API replicas never race on the same migration.
var migrateOnly = args.Contains("--migrate-only");
if (migrateOnly || config.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (usePostgres) await db.Database.MigrateAsync();
    else await db.Database.EnsureCreatedAsync();
    if (config.GetValue("Database:Seed", true)) await Seed.RunAsync(db);
}
if (migrateOnly) return;

app.Run();

public partial class Program;
