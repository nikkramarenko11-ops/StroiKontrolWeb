using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StroiKontrolWeb.Models;

[Table("employees")]
public class Employee
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Укажите ФИО сотрудника")]
    [MaxLength(150)]
    [Column("full_name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Укажите телефон")]
    [MaxLength(20)]
    [Column("phone")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Укажите должность")]
    [MaxLength(80)]
    [Column("position")]
    public string Position { get; set; } = "";

    [Required(ErrorMessage = "Укажите специальность")]
    [MaxLength(100)]
    [Column("specialty")]
    public string Specialty { get; set; } = "";

    public List<RepairObject> RepairObjects { get; set; } = new();
}