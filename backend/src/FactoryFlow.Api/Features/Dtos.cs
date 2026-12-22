using System.ComponentModel.DataAnnotations;
using FactoryFlow.Api.Domain;

namespace FactoryFlow.Api.Features;

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);
public record TokenResponse(string AccessToken);
public record UserDto(int Id, string Email, string FullName, string Role);

public record MaterialDto(int Id, string Code, string Name, string Unit, int Stock, int MinStock, bool IsLow);
public record CreateMaterialRequest(
    [Required, RegularExpression("^[A-Z0-9-]{3,32}$")] string Code,
    [Required, StringLength(200, MinimumLength = 1)] string Name,
    [Required, StringLength(16, MinimumLength = 1)] string Unit,
    [Range(0, int.MaxValue)] int MinStock);
public record ReceiveRequest([Range(1, 1_000_000)] int Quantity, [StringLength(500)] string? Note);
public record AdjustRequest([Range(0, int.MaxValue)] int NewStock, [Required, StringLength(500, MinimumLength = 3)] string Reason);
public record MovementDto(long Id, string Type, int Quantity, int StockAfter, string? Reference, string? Note, DateTime CreatedAt);

public record BomLineDto(int MaterialId, string MaterialCode, string MaterialName, string Unit, int QuantityPerUnit);
public record ProductDto(int Id, string Code, string Name, List<BomLineDto> Bom);
public record BomLineRequest(int MaterialId, [Range(1, 1_000_000)] int QuantityPerUnit);
public record CreateProductRequest(
    [Required, RegularExpression("^[A-Z0-9-]{3,32}$")] string Code,
    [Required, StringLength(200, MinimumLength = 1)] string Name,
    [Required, MinLength(1)] List<BomLineRequest> Bom);

public record CreateOrderRequest(int ProductId, [Range(1, 100_000)] int Quantity, DateOnly DueDate);
public record CompleteOrderRequest([Range(0, 100_000)] int ProducedQuantity, [Range(0, 100_000)] int ScrapQuantity);
public record RequirementDto(string MaterialCode, string MaterialName, string Unit, int Required, int InStock, bool Enough);
public record OrderDto(
    string Code, int ProductId, string ProductName, int Quantity, int ProducedQuantity, int ScrapQuantity,
    string Status, DateOnly DueDate, DateTime CreatedAt, DateTime? CompletedAt)
{
    public static OrderDto From(ProductionOrder o) => new(
        o.Code, o.ProductId, o.Product.Name, o.Quantity, o.ProducedQuantity, o.ScrapQuantity,
        o.Status.ToString(), o.DueDate, o.CreatedAt, o.CompletedAt);
}

public record DailyOutput(DateOnly Date, int Produced, int Scrap);
public record DashboardDto(
    Dictionary<string, int> OrdersByStatus, int OverdueOrders, List<MaterialDto> LowStock,
    List<DailyOutput> Output7Days, double ScrapRate, DateTime GeneratedAt);
