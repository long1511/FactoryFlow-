using System.Net;
using System.Net.Http.Json;
using FactoryFlow.Api.Features;

namespace FactoryFlow.Tests;

public class AuthTests
{
    [Fact]
    public async Task Login_and_me()
    {
        await using var app = new TestApp();
        var client = await app.As("planner");
        var me = await (await client.GetAsync("/api/auth/me")).Json<UserDto>();
        Assert.Equal("Planner", me.Role);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_look_the_same()
    {
        await using var app = new TestApp();
        var client = app.CreateClient();
        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = "admin@factoryflow.test", password = "nope-nope" });
        var unknown = await client.PostAsJsonAsync("/api/auth/login", new { email = "ghost@factoryflow.test", password = "nope-nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await wrong.Title(), await unknown.Title());
    }

    [Fact]
    public async Task Endpoints_require_a_token()
    {
        await using var app = new TestApp();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync("/api/materials")).StatusCode);
    }
}

public class MaterialTests
{
    [Fact]
    public async Task List_flags_low_stock_and_filters()
    {
        await using var app = new TestApp();
        var client = await app.As("operator");
        var low = await (await client.GetAsync("/api/materials?lowStock=true")).Json<List<MaterialDto>>();
        Assert.Equal(["MAT-THEP"], low.Select(m => m.Code));
        var search = await (await client.GetAsync("/api/materials?search=vít")).Json<List<MaterialDto>>();
        Assert.Single(search);
    }

    [Fact]
    public async Task Planner_creates_material_operator_cannot()
    {
        await using var app = new TestApp();
        var body = new { code = "MAT-KEO", name = "Keo dán gỗ", unit = "ml", minStock = 100 };
        Assert.Equal(HttpStatusCode.Forbidden, (await (await app.As("operator")).PostAsJsonAsync("/api/materials", body)).StatusCode);

        var planner = await app.As("planner");
        Assert.Equal(HttpStatusCode.Created, (await planner.PostAsJsonAsync("/api/materials", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await planner.PostAsJsonAsync("/api/materials", body)).StatusCode);
    }

    [Fact]
    public async Task Invalid_input_is_rejected_by_validation()
    {
        await using var app = new TestApp();
        var res = await (await app.As("planner")).PostAsJsonAsync("/api/materials", new { code = "bad code", name = "", unit = "", minStock = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Receipt_increases_stock_and_writes_the_ledger()
    {
        await using var app = new TestApp();
        var client = await app.As("planner");
        var wood = (await (await client.GetAsync("/api/materials?search=MAT-GO")).Json<List<MaterialDto>>()).Single();

        var after = await (await client.PostAsJsonAsync($"/api/materials/{wood.Id}/receipts", new { quantity = 50, note = "PO-001" })).Json<MaterialDto>();
        Assert.Equal(450, after.Stock);

        var moves = await (await client.GetAsync($"/api/materials/{wood.Id}/movements")).Json<List<MovementDto>>();
        Assert.Equal(("Receipt", 50, 450), (moves[0].Type, moves[0].Quantity, moves[0].StockAfter));
    }

    [Fact]
    public async Task Adjustment_is_admin_only_and_never_negative()
    {
        await using var app = new TestApp();
        var url = "/api/materials/1/adjustments";
        Assert.Equal(HttpStatusCode.Forbidden, (await (await app.As("planner")).PostAsJsonAsync(url, new { newStock = 10, reason = "kiểm kê" })).StatusCode);

        var admin = await app.As("admin");
        var ok = await (await admin.PostAsJsonAsync(url, new { newStock = 390, reason = "kiểm kê cuối tháng" })).Json<MaterialDto>();
        Assert.Equal(390, ok.Stock);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PostAsJsonAsync(url, new { newStock = 390, reason = "lặp lại" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(url, new { newStock = -5, reason = "âm" })).StatusCode);
    }
}
