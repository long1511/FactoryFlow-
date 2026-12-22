namespace FactoryFlow.Api.Domain;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Planner = "Planner";
    public const string Operator = "Operator";
    public static readonly string[] All = [Admin, Planner, Operator];
}

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public required string PasswordHash { get; set; }
    public required string Role { get; set; }
}

/// <summary>Raw material in the warehouse. Quantities are integers in the smallest unit (g, mm, piece).</summary>
public class Material
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Unit { get; set; }
    public int Stock { get; set; }
    public int MinStock { get; set; }

    /// <summary>Optimistic concurrency token: two releases touching the same material cannot both win.</summary>
    public int Version { get; set; }
}

public class Product
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public List<BomLine> Bom { get; set; } = [];
}

/// <summary>Bill of materials: how much of a material one unit of product needs.</summary>
public class BomLine
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public int QuantityPerUnit { get; set; }
}

public enum ProductionOrderStatus
{
    Draft,
    Released,
    InProgress,
    Completed,
    Cancelled,
}

public class ProductionOrder
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Quantity { get; set; }
    public int ProducedQuantity { get; set; }
    public int ScrapQuantity { get; set; }
    public ProductionOrderStatus Status { get; set; } = ProductionOrderStatus.Draft;
    public DateOnly DueDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int CreatedById { get; set; }

    public static readonly IReadOnlyDictionary<ProductionOrderStatus, ProductionOrderStatus[]> Transitions =
        new Dictionary<ProductionOrderStatus, ProductionOrderStatus[]>
        {
            [ProductionOrderStatus.Draft] = [ProductionOrderStatus.Released, ProductionOrderStatus.Cancelled],
            [ProductionOrderStatus.Released] = [ProductionOrderStatus.InProgress, ProductionOrderStatus.Cancelled],
            [ProductionOrderStatus.InProgress] = [ProductionOrderStatus.Completed],
            [ProductionOrderStatus.Completed] = [],
            [ProductionOrderStatus.Cancelled] = [],
        };

    public bool CanMoveTo(ProductionOrderStatus next) => Transitions[Status].Contains(next);
}

public enum MovementType
{
    Receipt,
    Consumption,
    Return,
    Adjustment,
}

/// <summary>Append-only stock ledger: every change of a material's stock leaves a row.</summary>
public class StockMovement
{
    public long Id { get; set; }
    public int MaterialId { get; set; }
    public MovementType Type { get; set; }
    public int Quantity { get; set; }
    public int StockAfter { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
