namespace PaymentsService.Models;

public class PaymentTransaction
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty; // PENDING, SUCCESS, FAILED
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string? FailureReason { get; set; }
}

