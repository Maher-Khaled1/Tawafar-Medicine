using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class Category
{
    public int Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string NameEn { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string NameAr { get; set; } = string.Empty;

    public ICollection<Medicine> Medicines { get; set; } = new List<Medicine>();
}
