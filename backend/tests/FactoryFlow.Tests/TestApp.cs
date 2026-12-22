using System.Net.Http.Headers;
using System.Net.Http.Json;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FactoryFlow.Tests;

/// <summary>
/// The real app (routing, auth, validation, EF Core) on a fresh database per test.
/// SQLite in memory by default; CI sets TEST_POSTGRES to run the same tests on PostgreSQL with migrations.
/// </summary>
public sealed class TestApp : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly SqliteConnection? _keepAlive;
    private readonly Dictionary<string, string> _tokens = new();

    public static string? Postgres => Environment.GetEnvironmentVariable("TEST_POSTGRES");

    public TestApp()
    {
        if (Postgres is { } pg)
        {
            _connectionString = $"{pg};Database=ff_test_{Guid.NewGuid():N}";
        }
        else
        {
            _connectionString = $"Data Source=file:ff_{Guid.NewGuid():N}?mode=memory&cache=shared";
            _keepAlive = new SqliteConnection(_connectionString);
            _keepAlive.Open();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("ConnectionStrings:Redis", "");
    }

    public async Task<HttpClient> As(string role)
    {
        var client = CreateClient();
        if (!_tokens.TryGetValue(role, out var token))
        {
            var res = await client.PostAsJsonAsync("/api/auth/login", new { email = $"{role}@factoryflow.test", password = "password123" });
            res.EnsureSuccessStatusCode();
            token = (await res.Content.ReadFromJsonAsync<TokenResponse>())!.AccessToken;
            _tokens[role] = token;
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public AppDbContext NewDb() => Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    public async Task<int> StockOf(string code)
    {
        await using var db = NewDb();
        return (await db.Materials.SingleAsync(m => m.Code == code)).Stock;
    }

    public override async ValueTask DisposeAsync()
    {
        if (Postgres is not null)
        {
            await using var db = NewDb();
            await db.Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
        _keepAlive?.Dispose();
    }
}

public static class HttpExtensions
{
    public static async Task<T> Json<T>(this HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<string> Title(this HttpResponseMessage res) =>
        (await res.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("title").GetString()!;
}
