using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace FactoryFlow.Tests;

/// <summary>Regression tests for the findings in security/ASSESSMENT.md.</summary>
public class SecurityTests
{
    private static string B64(string json) => Base64UrlEncoder(Encoding.UTF8.GetBytes(json));
    private static string Base64UrlEncoder(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [Fact]
    public async Task Api_responses_carry_security_headers()
    {
        await using var app = new TestApp();
        var res = await app.CreateClient().GetAsync("/api/materials");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("no-store", res.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Token_with_alg_none_is_rejected()
    {
        await using var app = new TestApp();
        var unsigned = $"{B64("{\"alg\":\"none\",\"typ\":\"JWT\"}")}.{B64("{\"sub\":\"1\",\"http://schemas.microsoft.com/ws/2008/06/identity/claims/role\":\"Admin\",\"exp\":4102444800}")}.";
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", unsigned);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/materials")).StatusCode);
    }

    [Fact]
    public async Task Tampered_role_claim_breaks_the_signature()
    {
        await using var app = new TestApp();
        var operatorClient = await app.As("operator");
        var token = operatorClient.DefaultRequestHeaders.Authorization!.Parameter!;
        var parts = token.Split('.');
        var payload = Encoding.UTF8.GetString(Base64Url.Decode(parts[1])).Replace("\"Operator\"", "\"Admin\"");
        var forged = $"{parts[0]}.{B64(payload)}.{parts[2]}";

        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/materials/1/adjustments", new { newStock = 0, reason = "forged" })).StatusCode);
    }

    [Fact]
    public async Task Errors_do_not_leak_internals()
    {
        await using var app = new TestApp();
        var res = await (await app.As("planner")).PostAsync("/api/production-orders/LSX-NOPE/release", null);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.DoesNotContain("   at ", body); // no stack trace
        Assert.DoesNotContain("Exception", body);
    }

    [Fact]
    public async Task Error_responses_keep_security_headers()
    {
        await using var app = new TestApp();
        var res = await (await app.As("planner")).GetAsync("/api/production-orders/LSX-NOPE");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Account_is_throttled_after_repeated_failures_even_from_other_ips()
    {
        await using var app = new TestApp();
        var client = app.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = "operator@factoryflow.test", password = "wrong-password" }),
            };
            req.Headers.Add("X-Forwarded-For", $"203.0.113.{i}");
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(req)).StatusCode);
        }
        // Even the right password is refused while the account is throttled ...
        var locked = await client.PostAsJsonAsync("/api/auth/login", new { email = "operator@factoryflow.test", password = "password123" });
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        // ... and other accounts are not affected.
        var other = await client.PostAsJsonAsync("/api/auth/login", new { email = "planner@factoryflow.test", password = "password123" });
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    private static class Base64Url
    {
        public static byte[] Decode(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
        }
    }
}
