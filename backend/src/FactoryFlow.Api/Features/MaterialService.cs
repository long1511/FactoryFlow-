using FactoryFlow.Api.Common;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Api.Features;

public class MaterialService(AppDbContext db, DashboardCache dashboard, TimeProvider clock)
{
    public static MaterialDto ToDto(Material m) => new(m.Id, m.Code, m.Name, m.Unit, m.Stock, m.MinStock, m.Stock <= m.MinStock);

    public async Task<List<MaterialDto>> ListAsync(string? search, bool lowStockOnly, CancellationToken ct)
    {
        var query = db.Materials.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            // lower() on both sides: case-insensitive on PostgreSQL and SQLite alike.
            var term = search.Trim().ToLower();
            query = query.Where(m => m.Name.ToLower().Contains(term) || m.Code.ToLower().Contains(term));
        }
        if (lowStockOnly) query = query.Where(m => m.Stock <= m.MinStock);
        var items = await query.OrderBy(m => m.Code).ToListAsync(ct);
        return items.Select(ToDto).ToList();
    }

    public async Task<MaterialDto> CreateAsync(CreateMaterialRequest req, CancellationToken ct)
    {
        if (await db.Materials.AnyAsync(m => m.Code == req.Code, ct))
            throw new DomainException("Mã vật tư đã tồn tại", StatusCodes.Status409Conflict);
        var material = new Material { Code = req.Code, Name = req.Name.Trim(), Unit = req.Unit.Trim(), MinStock = req.MinStock };
        db.Materials.Add(material);
        await db.SaveChangesAsync(ct);
        return ToDto(material);
    }

    public Task<MaterialDto> ReceiveAsync(int id, ReceiveRequest req, int userId, CancellationToken ct) =>
        ChangeStockAsync(id, userId, MovementType.Receipt, m => req.Quantity, req.Note, ct);

    public Task<MaterialDto> AdjustAsync(int id, AdjustRequest req, int userId, CancellationToken ct) =>
        ChangeStockAsync(id, userId, MovementType.Adjustment, m => req.NewStock - m.Stock, req.Reason, ct);

    private Task<MaterialDto> ChangeStockAsync(int id, int userId, MovementType type, Func<Material, int> delta, string? note, CancellationToken ct) =>
        Retry.OnConcurrencyConflict(db, async () =>
        {
            var material = await db.Materials.FindAsync([id], ct) ?? throw new NotFoundException("Không tìm thấy vật tư");
            var change = delta(material);
            if (change == 0) throw new DomainException("Số lượng không thay đổi");
            if (material.Stock + change < 0) throw new DomainException("Tồn kho không thể âm");
            material.Stock += change;
            db.StockMovements.Add(new StockMovement
            {
                MaterialId = material.Id, Type = type, Quantity = change, StockAfter = material.Stock,
                Note = note, UserId = userId, CreatedAt = clock.GetUtcNow().UtcDateTime,
            });
            await db.SaveChangesAsync(ct);
            await dashboard.InvalidateAsync(ct);
            return ToDto(material);
        });

    public async Task<List<MovementDto>> MovementsAsync(int id, CancellationToken ct)
    {
        if (!await db.Materials.AnyAsync(m => m.Id == id, ct)) throw new NotFoundException("Không tìm thấy vật tư");
        return await db.StockMovements.AsNoTracking()
            .Where(x => x.MaterialId == id)
            .OrderByDescending(x => x.Id)
            .Take(100)
            .Select(x => new MovementDto(x.Id, x.Type.ToString(), x.Quantity, x.StockAfter, x.Reference, x.Note, x.CreatedAt))
            .ToListAsync(ct);
    }
}
