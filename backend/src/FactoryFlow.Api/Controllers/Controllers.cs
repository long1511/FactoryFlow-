using FactoryFlow.Api.Auth;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Domain;
using FactoryFlow.Api.Features;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace FactoryFlow.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens, IDistributedCache cache) : ControllerBase
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        // Per-account throttle (finding FF-SEC-08): the per-IP limiter can be dodged with a spoofed
        // X-Forwarded-For when the app is reached without a proxy that overwrites it; the account key cannot.
        // Applied to unknown emails too, so the response never reveals whether an account exists.
        var key = $"login-fail:{email}";
        var failures = int.TryParse(await cache.GetStringAsync(key, ct), out var n) ? n : 0;
        if (failures >= MaxFailedLogins)
            return Problem(title: "Đăng nhập sai quá nhiều lần, thử lại sau 15 phút", statusCode: StatusCodes.Status429TooManyRequests);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        // One message for unknown email and wrong password: no account enumeration.
        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
        {
            await cache.SetStringAsync(key, (failures + 1).ToString(),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = LockoutWindow }, ct);
            return Problem(title: "Email hoặc mật khẩu không đúng", statusCode: StatusCodes.Status401Unauthorized);
        }

        await cache.RemoveAsync(key, ct);
        return new TokenResponse(tokens.Create(user));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var user = await db.Users.FindAsync([User.UserId()], ct);
        return user is null ? Unauthorized() : new UserDto(user.Id, user.Email, user.FullName, user.Role);
    }
}

[ApiController]
[Route("api/materials")]
[Authorize]
public class MaterialsController(MaterialService materials) : ControllerBase
{
    [HttpGet]
    public Task<List<MaterialDto>> List([FromQuery] string? search, [FromQuery] bool lowStock, CancellationToken ct) =>
        materials.ListAsync(search, lowStock, ct);

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Planner}")]
    public async Task<ActionResult<MaterialDto>> Create(CreateMaterialRequest req, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await materials.CreateAsync(req, ct));

    [HttpPost("{id:int}/receipts")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Planner}")]
    public Task<MaterialDto> Receive(int id, ReceiveRequest req, CancellationToken ct) =>
        materials.ReceiveAsync(id, req, User.UserId(), ct);

    [HttpPost("{id:int}/adjustments")]
    [Authorize(Roles = Roles.Admin)]
    public Task<MaterialDto> Adjust(int id, AdjustRequest req, CancellationToken ct) =>
        materials.AdjustAsync(id, req, User.UserId(), ct);

    [HttpGet("{id:int}/movements")]
    public Task<List<MovementDto>> Movements(int id, CancellationToken ct) => materials.MovementsAsync(id, ct);
}

[ApiController]
[Route("api/products")]
[Authorize]
public class ProductsController(ProductService products) : ControllerBase
{
    [HttpGet]
    public Task<List<ProductDto>> List(CancellationToken ct) => products.ListAsync(ct);

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Planner}")]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest req, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await products.CreateAsync(req, ct));
}

[ApiController]
[Route("api/production-orders")]
[Authorize]
public class ProductionOrdersController(ProductionOrderService orders) : ControllerBase
{
    private const string Planners = $"{Roles.Admin},{Roles.Planner}";
    private const string ShopFloor = $"{Roles.Admin},{Roles.Operator}";

    [HttpGet]
    public Task<List<OrderDto>> List([FromQuery] ProductionOrderStatus? status, CancellationToken ct) => orders.ListAsync(status, ct);

    [HttpGet("{code}")]
    public Task<OrderDto> Get(string code, CancellationToken ct) => orders.GetAsync(code, ct);

    [HttpGet("{code}/requirements")]
    public Task<List<RequirementDto>> Requirements(string code, CancellationToken ct) => orders.RequirementsAsync(code, ct);

    [HttpPost]
    [Authorize(Roles = Planners)]
    public async Task<ActionResult<OrderDto>> Create(CreateOrderRequest req, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await orders.CreateAsync(req, User.UserId(), ct));

    [HttpPost("{code}/release")]
    [Authorize(Roles = Planners)]
    public Task<OrderDto> Release(string code, CancellationToken ct) => orders.ReleaseAsync(code, User.UserId(), ct);

    [HttpPost("{code}/start")]
    [Authorize(Roles = ShopFloor)]
    public Task<OrderDto> Start(string code, CancellationToken ct) => orders.StartAsync(code, ct);

    [HttpPost("{code}/complete")]
    [Authorize(Roles = ShopFloor)]
    public Task<OrderDto> Complete(string code, CompleteOrderRequest req, CancellationToken ct) => orders.CompleteAsync(code, req, ct);

    [HttpPost("{code}/cancel")]
    [Authorize(Roles = Planners)]
    public Task<OrderDto> Cancel(string code, CancellationToken ct) => orders.CancelAsync(code, User.UserId(), ct);
}

[ApiController]
[Route("api/dashboard")]
[Authorize]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardDto> Get(CancellationToken ct) => dashboard.GetAsync(ct);
}
