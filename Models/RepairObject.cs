using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StroiKontrolWeb.Models;

[Table("repair_objects")]
public class RepairObject
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("employee_id")]
    public int EmployeeId { get; set; }

    public Employee? Employee { get; set; }

    [Required(ErrorMessage = "Укажите адрес объекта")]
    [MaxLength(250)]
    [Column("address")]
    public string Address { get; set; } = "";

    [Range(0.1, 100000, ErrorMessage = "Площадь должна быть больше 0")]
    [Column("area")]
    public decimal Area { get; set; }

    [Required(ErrorMessage = "Укажите номер договора")]
    [MaxLength(50)]
    [Column("contract_number")]
    public string ContractNumber { get; set; } = "";

    [Required]
    [MaxLength(30)]
    [Column("status")]
    public string Status { get; set; } = "В работе";

    public List<ChecklistItem> ChecklistItems { get; set; } = new();
}