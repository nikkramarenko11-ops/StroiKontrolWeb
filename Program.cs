using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StroiKontrolWeb.Data;
using StroiKontrolWeb.Models;

var builder = WebApplication.CreateBuilder(args);

// Если запущено на Render — берем порт из переменной PORT
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// Строка подключения: на Render берется из DATABASE_URL, локально — из appsettings.json
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
string connectionString;

if (!string.IsNullOrEmpty(databaseUrl))
{
    var uri = new Uri(databaseUrl);
    var userInfo = uri.UserInfo.Split(':', 2);
    var npgsqlBuilder = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = Uri.UnescapeDataString(userInfo[1]),
        Database = uri.AbsolutePath.TrimStart('/'),
        SslMode = SslMode.Prefer,
        TrustServerCertificate = true
    };
    connectionString = npgsqlBuilder.ToString();
}
else
{
    connectionString = builder.Configuration.GetConnectionString("Default")!;
}

builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<ApplicationContext>(options =>
    options.UseNpgsql(connectionString)
           .LogTo(Console.WriteLine, LogLevel.Information));

var app = builder.Build();

// Автосоздание таблиц и тестовых данных, если база пустая
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
    db.Database.EnsureCreated();

    if (!db.Employees.Any())
    {
        var emp1 = new Employee
        {
            FullName = "Иванов Иван Иванович",
            Phone = "+7 (900) 123-45-67",
            Position = "Прораб",
            Specialty = "Отделочные работы"
        };
        var emp2 = new Employee
        {
            FullName = "Петров Алексей Сергеевич",
            Phone = "+7 (900) 765-43-21",
            Position = "Мастер",
            Specialty = "Электромонтаж"
        };
        db.Employees.AddRange(emp1, emp2);
        db.SaveChanges();

        var s1 = new Service { Name = "Штукатурка стен по маякам", Unit = "м²", BasePrice = 650.00m };
        var s2 = new Service { Name = "Укладка керамической плитки", Unit = "м²", BasePrice = 1200.00m };
        var s3 = new Service { Name = "Грунтование стен", Unit = "м²", BasePrice = 120.00m };
        var s4 = new Service { Name = "Стяжка пола цементная", Unit = "м²", BasePrice = 550.00m };
        var s5 = new Service { Name = "Покраска стен в два слоя", Unit = "м²", BasePrice = 320.00m };
        db.Services.AddRange(s1, s2, s3, s4, s5);
        db.SaveChanges();

        var obj1 = new RepairObject
        {
            EmployeeId = emp1.Id,
            Address = "ул. Ленина, д. 45, кв. 12",
            Area = 64.50m,
            ContractNumber = "104-КР",
            Status = "В работе"
        };
        var obj2 = new RepairObject
        {
            EmployeeId = emp1.Id,
            Address = "пр. Мира, д. 18, офис 3",
            Area = 112.00m,
            ContractNumber = "112-КР",
            Status = "В работе"
        };
        var obj3 = new RepairObject
        {
            EmployeeId = emp1.Id,
            Address = "бул. Пушкина, д. 7, кв. 29",
            Area = 48.00m,
            ContractNumber = "119-КР",
            Status = "В работе"
        };
        var obj4 = new RepairObject
        {
            EmployeeId = emp2.Id,
            Address = "ул. Артема, д. 90, кв. 5",
            Area = 55.00m,
            ContractNumber = "098-КР",
            Status = "Сдан"
        };
        db.RepairObjects.AddRange(obj1, obj2, obj3, obj4);
        db.SaveChanges();

        db.ChecklistItems.AddRange(
            new ChecklistItem { RepairObjectId = obj1.Id, ServiceId = s1.Id, ActualVolume = 42.00m, IsCompleted = true, Cost = 27300.00m },
            new ChecklistItem { RepairObjectId = obj1.Id, ServiceId = s2.Id, ActualVolume = 18.00m, IsCompleted = true, Cost = 21600.00m },
            new ChecklistItem { RepairObjectId = obj1.Id, ServiceId = s3.Id, ActualVolume = 5.00m, IsCompleted = true, Cost = 600.00m },
            new ChecklistItem { RepairObjectId = obj2.Id, ServiceId = s3.Id, ActualVolume = 100.00m, IsCompleted = true, Cost = 12000.00m },
            new ChecklistItem { RepairObjectId = obj3.Id, ServiceId = s5.Id, ActualVolume = 30.00m, IsCompleted = true, Cost = 9600.00m }
        );
        db.SaveChanges();
    }
}

var supportedCultures = new[] { CultureInfo.InvariantCulture };
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Checklist}/{action=Index}/{id?}");

app.Run();