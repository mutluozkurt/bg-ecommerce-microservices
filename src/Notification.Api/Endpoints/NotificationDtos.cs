using System.ComponentModel.DataAnnotations;

namespace NotificationApi.Endpoints;

public record SendNotificationRequest(
    Guid OrderId,
    [Required, AllowedValues("Confirmed", "Cancelled")] string Status,
    [Required] string Email,
    [Required] string Phone);
