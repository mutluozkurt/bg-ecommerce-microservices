using System.ComponentModel.DataAnnotations;
using OrderApi.Data.Entities;

namespace OrderApi.Endpoints;

// Kurallara uymayan istek endpoint'e girmeden 400 alır (Program.cs: AddValidation).
public record CreateOrderRequest(
    [Required, MaxLength(256), RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", ErrorMessage = "Email is not valid.")]
    string CustomerEmail,

    [Required, RegularExpression(@"^\+?[0-9]{10,15}$", ErrorMessage = "Phone must contain 10-15 digits.")]
    string CustomerPhone,

    [Required, MinLength(1, ErrorMessage = "At least one item is required.")]
    List<OrderItemRequest> Items);

// struct olduğu için listede null ürün gelemez; gelirse istek 400 alır.
public record struct OrderItemRequest(
    int ProductId,
    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be positive.")] int Quantity);

public record OrderResponse(
    Guid Id, string CustomerEmail, string Status, string? CancelReason, DateTime CreatedAt, List<OrderItemResponse> Items)
{
    public static OrderResponse From(Order order) =>
        new(order.Id, order.CustomerEmail, order.Status.ToString(), order.CancelReason, order.CreatedAt,
            order.Items.Select(i => new OrderItemResponse(i.ProductId, i.Quantity)).ToList());
}

public record OrderItemResponse(int ProductId, int Quantity);

// Items yalnızca istenen sayfadır; sayılar bütün siparişleri kapsar.
public record OrderListResponse(List<OrderResponse> Items, int Total, int Pending, int Confirmed, int Cancelled)
{
    public static OrderListResponse From(List<Order> orders, Dictionary<OrderStatus, int> counts) =>
        new(orders.Select(OrderResponse.From).ToList(),
            counts.Values.Sum(),
            counts.GetValueOrDefault(OrderStatus.Pending),
            counts.GetValueOrDefault(OrderStatus.Confirmed),
            counts.GetValueOrDefault(OrderStatus.Cancelled));
}
