
using System.ComponentModel.DataAnnotations;

namespace RentalService.Models;

public class RentalRequest
{
    [Required]
    public string ResourceId { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(1, 4)]
    public int RentalDays { get; set; }
}
