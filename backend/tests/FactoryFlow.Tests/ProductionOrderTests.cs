using System.Net;
using System.Net.Http.Json;
using FactoryFlow.Api.Features;

namespace FactoryFlow.Tests;

public class ProductionOrderTests
{
    private static string Tomorrow => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)).ToString("yyyy-MM-dd");

    private static async Task<OrderDto> CreateOrder(HttpClient planner, string productCode, int quantity)
    {
        var products = await (await planner.GetAsync("/api/products")).Json<List<ProductDto>>();
        var product = products.Single(p => p.Code == productCode);
        return await (await planner.PostAsJsonAsync("/api/production-orders", new { productId = product.Id, quantity, dueDate = Tomorrow })).Json<OrderDto>();
    }

    [Fact]
    public async Task Release_consumes_the_bill_of_materials()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var order = await CreateOrder(planner, "SP-BAN", 10);
        Assert.Equal("Draft", order.Status);

        var needs = await (await planner.GetAsync($"/api/production-orders/{order.Code}/requirements")).Json<List<RequirementDto>>();
        Assert.Contains(needs, r => r.MaterialCode == "MAT-GO" && r.Required == 30 && r.Enough);

        var released = await (await planner.PostAsync($"/api/production-orders/{order.Code}/release", null)).Json<OrderDto>();
        Assert.Equal("Released", released.Status);
        Assert.Equal(400 - 30, await app.StockOf("MAT-GO"));
        Assert.Equal(5000 - 240, await app.StockOf("MAT-VIT"));
        Assert.Equal(20000 - 2500, await app.StockOf("MAT-SON"));
    }

    [Fact]
    public async Task Shortage_blocks_release_and_consumes_nothing()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var order = await CreateOrder(planner, "SP-GHE", 100); // needs 100 steel frames, 60 in stock

        var res = await planner.PostAsync($"/api/production-orders/{order.Code}/release", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Contains("Khung thép", await res.Title());
        Assert.Equal(400, await app.StockOf("MAT-GO")); // wood was available but must not be taken
        Assert.Equal(60, await app.StockOf("MAT-THEP"));
    }

    [Fact]
    public async Task Full_workflow_with_roles()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var op = await app.As("operator");
        var order = await CreateOrder(planner, "SP-BAN", 5);
        var url = $"/api/production-orders/{order.Code}";

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await op.PostAsync($"{url}/start", null)).StatusCode); // draft cannot start
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsync($"{url}/release", null)).StatusCode);
        await (await planner.PostAsync($"{url}/release", null)).Json<OrderDto>();
        await (await op.PostAsync($"{url}/start", null)).Json<OrderDto>();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await planner.PostAsync($"{url}/cancel", null)).StatusCode);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await op.PostAsJsonAsync($"{url}/complete", new { producedQuantity = 5, scrapQuantity = 1 })).StatusCode);
        var done = await (await op.PostAsJsonAsync($"{url}/complete", new { producedQuantity = 4, scrapQuantity = 1 })).Json<OrderDto>();
        Assert.Equal(("Completed", 4, 1), (done.Status, done.ProducedQuantity, done.ScrapQuantity));
        Assert.NotNull(done.CompletedAt);
    }

    [Fact]
    public async Task Cancelling_a_released_order_returns_materials()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var order = await CreateOrder(planner, "SP-GHE", 20);
        await (await planner.PostAsync($"/api/production-orders/{order.Code}/release", null)).Json<OrderDto>();
        Assert.Equal(40, await app.StockOf("MAT-THEP"));

        var cancelled = await (await planner.PostAsync($"/api/production-orders/{order.Code}/cancel", null)).Json<OrderDto>();
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal(60, await app.StockOf("MAT-THEP"));
    }

    [Fact]
    public async Task Due_date_in_the_past_is_rejected()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var res = await planner.PostAsJsonAsync("/api/production-orders", new { productId = 1, quantity = 1, dueDate = "2020-01-01" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
    }

    [Fact]
    public async Task Unknown_order_is_404_problem_details()
    {
        await using var app = new TestApp();
        var res = await (await app.As("operator")).GetAsync("/api/production-orders/LSX-NOPE");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Dashboard_reflects_changes_immediately_despite_cache()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var before = await (await planner.GetAsync("/api/dashboard")).Json<DashboardDto>();
        Assert.Equal(0, before.OrdersByStatus["Draft"]);
        Assert.Contains(before.LowStock, m => m.Code == "MAT-THEP");

        await CreateOrder(planner, "SP-BAN", 1);
        var after = await (await planner.GetAsync("/api/dashboard")).Json<DashboardDto>();
        Assert.Equal(1, after.OrdersByStatus["Draft"]);
    }
}

public class ProductTests
{
    [Fact]
    public async Task Create_product_with_bom_and_reject_bad_bom()
    {
        await using var app = new TestApp();
        var planner = await app.As("planner");
        var created = await planner.PostAsJsonAsync("/api/products", new { code = "SP-KE", name = "Kệ sách", bom = new[] { new { materialId = 1, quantityPerUnit = 4 } } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var duplicate = new { code = "SP-KE2", name = "Kệ", bom = new[] { new { materialId = 1, quantityPerUnit = 1 }, new { materialId = 1, quantityPerUnit = 2 } } };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await planner.PostAsJsonAsync("/api/products", duplicate)).StatusCode);

        var unknown = new { code = "SP-KE3", name = "Kệ", bom = new[] { new { materialId = 999, quantityPerUnit = 1 } } };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await planner.PostAsJsonAsync("/api/products", unknown)).StatusCode);
    }
}
