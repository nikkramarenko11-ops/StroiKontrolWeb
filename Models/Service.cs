using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StroiKontrolWeb.Models;

[Table("services")]
public class Service
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Укажите наименование услуги")]
    [MaxLength(200)]
    [Column("name")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Укажите единицу измерения")]
    [MaxLength(20)]
    [Column("unit")]
    public string Unit { get; set; } = "";

    [Range(0.01, 1000000, ErrorMessage = "Цена должна быть больше 0")]
    [Column("base_price")]
    public decimal BasePrice { get; set; }

    public List<ChecklistItem> ChecklistItems { get; set; } = new();
}