using System.Security.Cryptography;
using FactoryFlow.Api.Common;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Api.Features;

public class ProductionOrderService(AppDbContext db, DashboardCache dashboard, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<ProductionOrder> Orders => db.ProductionOrders.Include(o => o.Product);

    public async Task<List<OrderDto>> ListAsync(ProductionOrderStatus? status, CancellationToken ct)
    {
        var query = Orders.AsNoTracking();
        if (status is not null) query = query.Where(o => o.Status == status);
        var orders = await query.OrderBy(o => o.DueDate).ThenBy(o => o.Id).Take(200).ToListAsync(ct);
        return orders.Select(OrderDto.From).ToList();
    }

    public async Task<OrderDto> GetAsync(string code, CancellationToken ct) => OrderDto.From(await FindAsync(code, ct));

    private async Task<ProductionOrder> FindAsync(string code, CancellationToken ct) =>
        await Orders.FirstOrDefaultAsync(o => o.Code == code, ct) ?? throw new NotFoundException("Không tìm thấy lệnh sản xuất");

    public async Task<OrderDto> CreateAsync(CreateOrderRequest req, int userId, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([req.ProductId], ct) ?? throw new DomainException("Sản phẩm không tồn tại");
        if (req.DueDate < DateOnly.FromDateTime(Now)) throw new DomainException("Hạn hoàn thành không được ở quá khứ");

        var order = new ProductionOrder
        {
            Code = $"LSX{Now:yyMMdd}-{RandomNumberGenerator.GetHexString(4)}",
            ProductId = product.Id,
            Product = product,
            Quantity = req.Quantity,
            DueDate = req.DueDate,
            CreatedAt = Now,
            CreatedById = userId,
        };
        db.ProductionOrders.Add(order);
        await db.SaveChangesAsync(ct);
        await dashboard.InvalidateAsync(ct);
        return OrderDto.From(order);
    }

    /// <summary>What releasing the order would consume, compared with current stock.</summary>
    public async Task<List<RequirementDto>> RequirementsAsync(string code, CancellationToken ct)
    {
        var order = await FindAsync(code, ct);
        var bom = await db.BomLines.AsNoTracking().Include(l => l.Material).Where(l => l.ProductId == order.ProductId).ToListAsync(ct);
        return bom.Select(l =>
        {
            var required = l.QuantityPerUnit * order.Quantity;
            return new RequirementDto(l.Material.Code, l.Material.Name, l.Material.Unit, required, l.Material.Stock, l.Material.Stock >= required);
        }).ToList();
    }

    /// <summary>Release = issue all materials of the BOM to the shop floor, all or nothing.</summary>
    public Task<OrderDto> ReleaseAsync(string code, int userId, CancellationToken ct) =>
        Retry.OnConcurrencyConflict(db, async () =>
        {
            var order = await FindAsync(code, ct);
            EnsureCanMove(order, ProductionOrderStatus.Released);

            var bom = await db.BomLines.Include(l => l.Material).Where(l => l.ProductId == order.ProductId).ToListAsync(ct);
            var shortages = bom
                .Where(l => l.Material.Stock < l.QuantityPerUnit * order.Quantity)
                .Select(l => $"{l.Material.Name} (cần {l.QuantityPerUnit * order.Quantity}, còn {l.Material.Stock})")
                .ToList();
            if (shortages.Count > 0) throw new DomainException("Thiếu vật tư: " + string.Join("; ", shortages));

            foreach (var line in bom)
                Move(line.Material, MovementType.Consumption, -line.QuantityPerUnit * order.Quantity, order.Code, userId);
            order.Status = ProductionOrderStatus.Released;

            await db.SaveChangesAsync(ct);
            await dashboard.InvalidateAsync(ct);
            return OrderDto.From(order);
        });

    public async Task<OrderDto> StartAsync(string code, CancellationToken ct)
    {
        var order = await FindAsync(code, ct);
        EnsureCanMove(order, ProductionOrderStatus.InProgress);
        order.Status = ProductionOrderStatus.InProgress;
        await db.SaveChangesAsync(ct);
        await dashboard.InvalidateAsync(ct);
        return OrderDto.From(order);
    }

    public async Task<OrderDto> CompleteAsync(string code, CompleteOrderRequest req, CancellationToken ct)
    {
        var order = await FindAsync(code, ct);
        EnsureCanMove(order, ProductionOrderStatus.Completed);
        if (req.ProducedQuantity + req.ScrapQuantity == 0) throw new DomainException("Phải báo cáo số lượng đạt hoặc lỗi");
        if (req.ProducedQuantity + req.ScrapQuantity > order.Quantity)
            throw new DomainException($"Tổng đạt và lỗi vượt số lượng lệnh ({order.Quantity})");

        order.ProducedQuantity = req.ProducedQuantity;
        order.ScrapQuantity = req.ScrapQuantity;
        order.Status = ProductionOrderStatus.Completed;
        order.CompletedAt = Now;
        await db.SaveChangesAsync(ct);
        await dashboard.InvalidateAsync(ct);
        return OrderDto.From(order);
    }

    /// <summary>Cancelling a released order returns its materials to stock.</summary>
    public Task<OrderDto> CancelAsync(string code, int userId, CancellationToken ct) =>
        Retry.OnConcurrencyConflict(db, async () =>
        {
            var order = await FindAsync(code, ct);
            EnsureCanMove(order, ProductionOrderStatus.Cancelled);
            if (order.Status == ProductionOrderStatus.Released)
            {
                var bom = await db.BomLines.Include(l => l.Material).Where(l => l.ProductId == order.ProductId).ToListAsync(ct);
                foreach (var line in bom)
                    Move(line.Material, MovementType.Return, line.QuantityPerUnit * order.Quantity, order.Code, userId);
            }
            order.Status = ProductionOrderStatus.Cancelled;
            await db.SaveChangesAsync(ct);
            await dashboard.InvalidateAsync(ct);
            return OrderDto.From(order);
        });

    private static void EnsureCanMove(ProductionOrder order, ProductionOrderStatus next)
    {
        if (!order.CanMoveTo(next))
            throw new DomainException($"Không thể chuyển lệnh từ {order.Status} sang {next}");
    }

    private void Move(Material material, MovementType type, int quantity, string reference, int userId)
    {
        material.Stock += quantity;
        db.StockMovements.Add(new StockMovement
        {
            MaterialId = material.Id, Type = type, Quantity = quantity, StockAfter = material.Stock,
            Reference = reference, UserId = userId, CreatedAt = Now,
        });
    }
}
