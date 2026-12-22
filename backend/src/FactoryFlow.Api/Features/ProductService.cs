using FactoryFlow.Api.Common;
using FactoryFlow.Api.Data;
using FactoryFlow.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Api.Features;

public class ProductService(AppDbContext db)
{
    private static ProductDto ToDto(Product p) => new(p.Id, p.Code, p.Name,
        p.Bom.Select(l => new BomLineDto(l.MaterialId, l.Material.Code, l.Material.Name, l.Material.Unit, l.QuantityPerUnit)).ToList());

    public async Task<List<ProductDto>> ListAsync(CancellationToken ct)
    {
        var products = await db.Products.AsNoTracking().Include(p => p.Bom).ThenInclude(l => l.Material).OrderBy(p => p.Code).ToListAsync(ct);
        return products.Select(ToDto).ToList();
    }

    public async Task<ProductDto> CreateAsync(CreateProductRequest req, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Code == req.Code, ct))
            throw new DomainException("Mã sản phẩm đã tồn tại", StatusCodes.Status409Conflict);
        if (req.Bom.Select(l => l.MaterialId).Distinct().Count() != req.Bom.Count)
            throw new DomainException("Một vật tư chỉ được khai báo một lần trong định mức");

        var ids = req.Bom.Select(l => l.MaterialId).ToList();
        var materials = await db.Materials.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
        if (materials.Count != ids.Count) throw new DomainException("Định mức có vật tư không tồn tại");

        var product = new Product
        {
            Code = req.Code,
            Name = req.Name.Trim(),
            Bom = req.Bom.Select(l => new BomLine { Material = materials[l.MaterialId], QuantityPerUnit = l.QuantityPerUnit }).ToList(),
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return ToDto(product);
    }
}
