using System.Text.Json;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Api.Features;

public class DashboardService(AppDbContext db, DashboardCache cache, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<DashboardDto> GetAsync(CancellationToken ct)
    {
        var cached = await cache.GetAsync(ct);
        if (cached is not null) return JsonSerializer.Deserialize<DashboardDto>(cached, Json)!;

        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);

        // Aggregates run in the database (GROUP BY / COUNT), not over loaded rows.
        var byStatus = await db.ProductionOrders.GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status.ToString(), x => x.Count, ct);
        foreach (var s in Enum.GetNames<ProductionOrderStatus>()) byStatus.TryAdd(s, 0);

        var overdue = await db.ProductionOrders.CountAsync(o =>
            o.DueDate < today && o.Status != ProductionOrderStatus.Completed && o.Status != ProductionOrderStatus.Cancelled, ct);

        var low = await db.Materials.AsNoTracking().Where(m => m.Stock <= m.MinStock).OrderBy(m => m.Stock).Take(10).ToListAsync(ct);

        var since = now.Date.AddDays(-6);
        var completed = await db.ProductionOrders.AsNoTracking()
            .Where(o => o.Status == ProductionOrderStatus.Completed && o.CompletedAt >= since)
            .Select(o => new { o.CompletedAt, o.ProducedQuantity, o.ScrapQuantity })
            .ToListAsync(ct);
        var output = Enumerable.Range(0, 7).Select(i => DateOnly.FromDateTime(since.AddDays(i))).Select(day =>
        {
            var rows = completed.Where(c => DateOnly.FromDateTime(c.CompletedAt!.Value) == day).ToList();
            return new DailyOutput(day, rows.Sum(r => r.ProducedQuantity), rows.Sum(r => r.ScrapQuantity));
        }).ToList();
        var produced = output.Sum(o => o.Produced);
        var scrap = output.Sum(o => o.Scrap);

        var dto = new DashboardDto(byStatus, overdue, low.Select(MaterialService.ToDto).ToList(), output,
            produced + scrap == 0 ? 0 : Math.Round((double)scrap / (produced + scrap), 4), now);
        await cache.SetAsync(JsonSerializer.Serialize(dto, Json), ct);
        return dto;
    }
}
