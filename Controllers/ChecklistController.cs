using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StroiKontrolWeb.Data;
using StroiKontrolWeb.Models;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace StroiKontrolWeb.Controllers;

public class ChecklistController : Controller
{
    private readonly ApplicationContext _db;

    public ChecklistController(ApplicationContext db)
    {
        _db = db;
    }

    // GET: /Checklist (Список всех позиций + фильтр по активным объектам)
    public async Task<IActionResult> Index(int? objectId)
    {
        var activeObjects = await _db.RepairObjects
            .Include(r => r.Employee)
            .Where(r => r.Status == "В работе")
            .OrderBy(r => r.Id)
            .ToListAsync();

        var query = _db.ChecklistItems
            .Include(c => c.RepairObject)
                .ThenInclude(r => r!.Employee)
            .Include(c => c.Service)
            .AsQueryable();

        if (objectId.HasValue)
        {
            query = query.Where(c => c.RepairObjectId == objectId.Value);
        }

        var items = await query.OrderBy(c => c.Id).ToListAsync();

        ViewBag.Objects = activeObjects;
        ViewBag.SelectedObjectId = objectId;
        ViewBag.TotalCost = items.Where(i => i.IsCompleted).Sum(i => i.Cost);

        return View(items);
    }

    // GET: /Checklist/Details/5 (Просмотр одной записи)
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var item = await _db.ChecklistItems
            .Include(c => c.RepairObject)
                .ThenInclude(r => r!.Employee)
            .Include(c => c.Service)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (item == null) return NotFound();

        return View(item);
    }

    // GET: /Checklist/Create (Форма добавления работы)
    public async Task<IActionResult> Create(int? objectId)
    {
        await PopulateDropdowns(objectId);
        return View(new ChecklistItem
        {
            RepairObjectId = objectId ?? 0,
            IsCompleted = true
        });
    }

    // POST: /Checklist/Create (Сохранение с авторасчетом стоимости)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ChecklistItem item)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(item.RepairObjectId, item.ServiceId);
            return View(item);
        }

        var service = await _db.Services.FindAsync(item.ServiceId);
        if (service == null)
        {
            ModelState.AddModelError("ServiceId", "Выбранная услуга не найдена в каталоге");
            await PopulateDropdowns(item.RepairObjectId, item.ServiceId);
            return View(item);
        }

        item.Cost = Math.Round(item.ActualVolume * service.BasePrice, 2);

        _db.ChecklistItems.Add(item);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Работа «{service.Name}» добавлена! Стоимость: {item.Cost:N2} ₽";
        return RedirectToAction(nameof(Index), new { objectId = item.RepairObjectId });
    }

    // GET: /Checklist/Edit/5 (Форма редактирования)
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var item = await _db.ChecklistItems.FindAsync(id);
        if (item == null) return NotFound();

        await PopulateDropdowns(item.RepairObjectId, item.ServiceId);
        return View(item);
    }

    // POST: /Checklist/Edit/5 (Сохранение изменений с перерасчетом)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ChecklistItem item)
    {
        if (id != item.Id) return NotFound();

        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(item.RepairObjectId, item.ServiceId);
            return View(item);
        }

        var service = await _db.Services.FindAsync(item.ServiceId);
        if (service == null)
        {
            ModelState.AddModelError("ServiceId", "Выбранная услуга не найдена в каталоге");
            await PopulateDropdowns(item.RepairObjectId, item.ServiceId);
            return View(item);
        }

        item.Cost = Math.Round(item.ActualVolume * service.BasePrice, 2);

        _db.Update(item);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Позиция обновлена! Новая стоимость: {item.Cost:N2} ₽";
        return RedirectToAction(nameof(Index), new { objectId = item.RepairObjectId });
    }

    // POST: /Checklist/Delete/5 (Удаление позиции)
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var item = await _db.ChecklistItems.FindAsync(id);
        int? objectId = item?.RepairObjectId;

        if (item != null)
        {
            _db.ChecklistItems.Remove(item);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Позиция удалена из чек-листа.";
        }

        return RedirectToAction(nameof(Index), new { objectId });
    }

    private async Task PopulateDropdowns(int? selectedObjectId = null, int? selectedServiceId = null)
    {
        var objects = await _db.RepairObjects
            .Where(r => r.Status == "В работе")
            .OrderBy(r => r.Id)
            .Select(r => new { r.Id, Title = $"{r.Address} (дог. {r.ContractNumber})" })
            .ToListAsync();

        var services = await _db.Services
            .OrderBy(s => s.Id)
            .Select(s => new { s.Id, Title = $"{s.Name} — {s.BasePrice:N2} ₽/{s.Unit}" })
            .ToListAsync();

        ViewBag.RepairObjects = new SelectList(objects, "Id", "Title", selectedObjectId);
        ViewBag.Services = new SelectList(services, "Id", "Title", selectedServiceId);
    }
// GET: /Checklist/ExportToExcel?objectId=1
    public async Task<IActionResult> ExportToExcel(int? objectId)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        var query = _db.ChecklistItems
            .Include(c => c.RepairObject)
                .ThenInclude(r => r!.Employee)
            .Include(c => c.Service)
            .AsQueryable();

        if (objectId.HasValue)
        {
            query = query.Where(c => c.RepairObjectId == objectId.Value);
        }

        var items = await query.OrderBy(c => c.Id).ToListAsync();
        var selectedObject = objectId.HasValue 
            ? await _db.RepairObjects.Include(r => r.Employee).FirstOrDefaultAsync(r => r.Id == objectId.Value)
            : null;

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("Смета выполненных работ");

        // 1. Заголовок отчета
        ws.Cells["A1:F1"].Merge = true;
        ws.Cells["A1"].Value = "СИСТЕМА «СТРОЙКОНТРОЛЬ» — АКТ ВЫПОЛНЕННЫХ РАБОТ";
        ws.Cells["A1"].Style.Font.Bold = true;
        ws.Cells["A1"].Style.Font.Size = 14;
        ws.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        ws.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
        ws.Cells["A1"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(225, 213, 231));

        // 2. Реквизиты объекта
        ws.Cells["A3"].Value = "Объект:";
        ws.Cells["B3"].Value = selectedObject != null ? selectedObject.Address : "Все объекты";
        ws.Cells["A4"].Value = "Договор:";
        ws.Cells["B4"].Value = selectedObject != null ? selectedObject.ContractNumber : "Сводный отчет";
        ws.Cells["A5"].Value = "Ответственный прораб:";
        ws.Cells["B5"].Value = selectedObject?.Employee != null ? selectedObject.Employee.FullName : "Все сотрудники";
        ws.Cells["A6"].Value = "Дата формирования:";
        ws.Cells["B6"].Value = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        ws.Cells["A3:A6"].Style.Font.Bold = true;

        // 3. Шапка таблицы
        int startRow = 8;
        string[] headers = { "№ п/п", "Наименование услуги", "Ед. изм.", "Тариф (₽)", "Фактический объем", "Стоимость (₽)" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cells[startRow, i + 1];
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(122, 90, 135));
            cell.Style.Font.Color.SetColor(System.Drawing.Color.White);
            cell.Style.Border.BorderAround(ExcelBorderStyle.Thin);
        }

        // 4. Заполнение строк данными
        int row = startRow + 1;
        int index = 1;
        foreach (var item in items)
        {
            ws.Cells[row, 1].Value = index++;
            ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 2].Value = item.Service?.Name;
            ws.Cells[row, 3].Value = item.Service?.Unit;
            ws.Cells[row, 3].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 4].Value = item.Service?.BasePrice;
            ws.Cells[row, 4].Style.Numberformat.Format = "#,##0.00";
            ws.Cells[row, 5].Value = item.ActualVolume;
            ws.Cells[row, 5].Style.Numberformat.Format = "#,##0.00";
            ws.Cells[row, 6].Value = item.Cost;
            ws.Cells[row, 6].Style.Numberformat.Format = "#,##0.00";

            for (int col = 1; col <= 6; col++)
            {
                ws.Cells[row, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
            }
            row++;
        }

        // 5. Итоговая строка с формулой SUM
        ws.Cells[row, 1, row, 5].Merge = true;
        ws.Cells[row, 1].Value = "ИТОГО К ОПЛАТЕ:";
        ws.Cells[row, 1].Style.Font.Bold = true;
        ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

        ws.Cells[row, 6].Formula = $"SUM(F{startRow + 1}:F{row - 1})";
        ws.Cells[row, 6].Calculate();
        ws.Cells[row, 6].Style.Font.Bold = true;
        ws.Cells[row, 6].Style.Numberformat.Format = "#,##0.00 ₽";

        for (int col = 1; col <= 6; col++)
        {
            ws.Cells[row, col].Style.Border.BorderAround(ExcelBorderStyle.Thin);
            ws.Cells[row, col].Style.Fill.PatternType = ExcelFillStyle.Solid;
            ws.Cells[row, col].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(240, 240, 240));
        }

        ws.Cells[ws.Dimension.Address].AutoFitColumns();

        var fileBytes = await package.GetAsByteArrayAsync();
        string fileName = $"Smeta_{selectedObject?.ContractNumber ?? "All"}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";

        return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}