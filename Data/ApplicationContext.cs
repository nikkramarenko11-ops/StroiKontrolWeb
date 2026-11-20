using Microsoft.EntityFrameworkCore;
using StroiKontrolWeb.Models;

namespace StroiKontrolWeb.Data;

public class ApplicationContext : DbContext
{
    public DbSet<Employee> Employees { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<RepairObject> RepairObjects { get; set; }
    public DbSet<ChecklistItem> ChecklistItems { get; set; }

    public ApplicationContext(DbContextOptions<ApplicationContext> options)
        : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RepairObject>()
            .HasOne(r => r.Employee)
            .WithMany(e => e.RepairObjects)
            .HasForeignKey(r => r.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ChecklistItem>()
            .HasOne(c => c.RepairObject)
            .WithMany(r => r.ChecklistItems)
            .HasForeignKey(c => c.RepairObjectId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ChecklistItem>()
            .HasOne(c => c.Service)
            .WithMany(s => s.ChecklistItems)
            .HasForeignKey(c => c.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}