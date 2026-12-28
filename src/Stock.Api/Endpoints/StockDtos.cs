using System.ComponentModel.DataAnnotations;
using StockApi.Data.Entities;

namespace StockApi.Endpoints;

public record DecreaseStockRequest(
    Guid OrderId,

    [Required, MinLength(1, ErrorMessage = "At least one item is required.")]
    List<StockItemRequest> Items);

public record struct StockItemRequest(
    int ProductId,
    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be positive.")] int Quantity);

public record DecreaseStockResponse(Guid OrderId, string Result, string? Reason)
{
    public static DecreaseStockResponse From(StockOperation operation) =>
        new(operation.OrderId, operation.Result.ToString(), operation.Reason);
}

public record ProductResponse(int Id, string Name, int StockQuantity)
{
    public static ProductResponse From(Product product) =>
        new(product.Id, product.Name, product.StockQuantity);
}
