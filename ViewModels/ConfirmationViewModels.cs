using System.ComponentModel.DataAnnotations;
using Tawafar_v1.Models;

namespace Tawafar_v1.ViewModels;

public sealed class SubmitConfirmationViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int MedicineId { get; set; }

    [Required]
    public ConfirmationResult Result { get; set; }

    public string? ReturnUrl { get; set; }
}
