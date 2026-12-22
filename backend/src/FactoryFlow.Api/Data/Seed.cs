using FactoryFlow.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Api.Data;

public static class Seed
{
    public static async Task RunAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        string Hash(string p) => BCrypt.Net.BCrypt.HashPassword(p);
        db.Users.AddRange(
            new User { Email = "admin@factoryflow.test", FullName = "Quản trị", Role = Roles.Admin, PasswordHash = Hash("password123") },
            new User { Email = "planner@factoryflow.test", FullName = "Kế hoạch sản xuất", Role = Roles.Planner, PasswordHash = Hash("password123") },
            new User { Email = "operator@factoryflow.test", FullName = "Tổ trưởng xưởng", Role = Roles.Operator, PasswordHash = Hash("password123") });

        var wood = new Material { Code = "MAT-GO", Name = "Gỗ thông tấm", Unit = "tấm", Stock = 400, MinStock = 100 };
        var screw = new Material { Code = "MAT-VIT", Name = "Vít 4x30", Unit = "cái", Stock = 5000, MinStock = 1000 };
        var paint = new Material { Code = "MAT-SON", Name = "Sơn PU", Unit = "ml", Stock = 20000, MinStock = 5000 };
        var steel = new Material { Code = "MAT-THEP", Name = "Khung thép", Unit = "bộ", Stock = 60, MinStock = 80 };
        db.Materials.AddRange(wood, screw, paint, steel);

        db.Products.AddRange(
            new Product
            {
                Code = "SP-BAN",
                Name = "Bàn làm việc",
                Bom = [new BomLine { Material = wood, QuantityPerUnit = 3 }, new BomLine { Material = screw, QuantityPerUnit = 24 }, new BomLine { Material = paint, QuantityPerUnit = 250 }],
            },
            new Product
            {
                Code = "SP-GHE",
                Name = "Ghế xếp",
                Bom = [new BomLine { Material = steel, QuantityPerUnit = 1 }, new BomLine { Material = wood, QuantityPerUnit = 1 }, new BomLine { Material = screw, QuantityPerUnit = 8 }],
            });
        await db.SaveChangesAsync();
    }
}
