using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StroiKontrolWeb.Models;

[Table("checklist_items")]
public class ChecklistItem
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Выберите объект ремонта")]
    [Column("repair_object_id")]
    public int RepairObjectId { get; set; }

    public RepairObject? RepairObject { get; set; }

    [Required(ErrorMessage = "Выберите услугу из каталога")]
    [Column("service_id")]
    public int ServiceId { get; set; }

    public Service? Service { get; set; }

    [Required(ErrorMessage = "Введите фактический объем")]
    [Range(0.01, 100000, ErrorMessage = "Объем должен быть больше 0")]
    [Column("actual_volume")]
    public decimal ActualVolume { get; set; }

    [Column("is_completed")]
    public bool IsCompleted { get; set; } = true;

    [Column("cost")]
    public decimal Cost { get; set; }
}