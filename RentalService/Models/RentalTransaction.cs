
namespace RentalService.Models;

public class RentalTransaction
{
    public string Id { get; set; } = string.Empty;

    public string ResourceId { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public int RentalDays { get; set; }

    public int CreditsReserved { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
