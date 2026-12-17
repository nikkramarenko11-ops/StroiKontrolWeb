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
    // 1. ПРОСТОЙ ОТЧЕТ: Каталог строительных услуг и расценок
    public async Task<IActionResult> ExportServicesCatalog()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        var services = await _db.Services.OrderBy(s => s.Id).ToListAsync();

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("Прейскурант услуг");

        // Заголовок
        ws.Cells["A1:D1"].Merge = true;
        ws.Cells["A1"].Value = "КАТАЛОГ СТРОИТЕЛЬНЫХ УСЛУГ И РАСЦЕНОК";
        ws.Cells["A1"].Style.Font.Bold = true;
        ws.Cells["A1"].Style.Font.Size = 13;
        ws.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

        ws.Cells["A3"].Value = "Организация:";
        ws.Cells["B3"].Value = "ООО «СтройКонтроль»";
        ws.Cells["A4"].Value = "Дата формирования:";
        ws.Cells["B4"].Value = DateTime.Now.ToString("dd.MM.yyyy");
        ws.Cells["A3:A4"].Style.Font.Bold = true;

        // Шапка таблицы
        int row = 6;
        string[] headers = { "Код услуги", "Наименование технологической операции", "Ед. изм.", "Базовый тариф (руб.)" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cells[row, i + 1];
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(225, 213, 231));
            cell.Style.Border.BorderAround(ExcelBorderStyle.Thin);
        }

        // Данные
        row++;
        foreach (var s in services)
        {
            ws.Cells[row, 1].Value = s.Id;
            ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 2].Value = s.Name;
            ws.Cells[row, 3].Value = s.Unit;
            ws.Cells[row, 3].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 4].Value = s.BasePrice;
            ws.Cells[row, 4].Style.Numberformat.Format = "#,##0.00";

            for (int c = 1; c <= 4; c++) ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
            row++;
        }

        ws.Cells[row, 1, row, 3].Merge = true;
        ws.Cells[row, 1].Value = "Всего активных позиций в каталоге:";
        ws.Cells[row, 1].Style.Font.Bold = true;
        ws.Cells[row, 4].Value = services.Count;
        ws.Cells[row, 4].Style.Font.Bold = true;

        ws.Cells[ws.Dimension.Address].AutoFitColumns();
        var bytes = await package.GetAsByteArrayAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Catalog_Services_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    // 2. СЛОЖНЫЙ ОТЧЕТ №1: Официальный Акт о приемке выполненных работ (Форма КС-2)
    public async Task<IActionResult> ExportActKS2(int? objectId)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        var query = _db.ChecklistItems
            .Include(c => c.RepairObject).ThenInclude(r => r!.Employee)
            .Include(c => c.Service)
            .AsQueryable();

        if (objectId.HasValue) query = query.Where(c => c.RepairObjectId == objectId.Value);
        var items = await query.OrderBy(c => c.Id).ToListAsync();

        var selectedObject = objectId.HasValue 
            ? await _db.RepairObjects.Include(r => r.Employee).FirstOrDefaultAsync(r => r.Id == objectId.Value)
            : null;

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("Акт КС-2");

        // Верхний правый блок по Госкомстату
        ws.Cells["H1:K1"].Merge = true;
        ws.Cells["H1"].Value = "Унифицированная форма № КС-2";
        ws.Cells["H2:K2"].Merge = true;
        ws.Cells["H2"].Value = "Утверждена постановлением Госкомстата России";
        ws.Cells["H3:K3"].Merge = true;
        ws.Cells["H3"].Value = "от 11.11.99 № 100";
        ws.Cells["H1:H3"].Style.Font.Size = 8;
        ws.Cells["H1:H3"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

        ws.Cells["K5"].Value = "Код";
        ws.Cells["K5"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        ws.Cells["I6"].Value = "Форма по ОКУД";
        ws.Cells["K6"].Value = "0322005";
        ws.Cells["K6"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

        // Стороны договора
        ws.Cells["A7"].Value = "Инвестор:";
        ws.Cells["C7"].Value = "ООО «Регион-Инвест», Макеевка";
        ws.Cells["A8"].Value = "Заказчик (Генподрядчик):";
        ws.Cells["C8"].Value = "ПСБ отделение М14, Макеевка, ул. Ленина, д. 72";
        ws.Cells["A9"].Value = "Подрядчик (Субподрядчик):";
        ws.Cells["C9"].Value = "ООО «СтройКонтроль», ИНН 12099911";
        ws.Cells["A10"].Value = "Стройка (объект):";
        ws.Cells["C10"].Value = selectedObject != null ? selectedObject.Address : "Сводный объект по объектам в работе";
        ws.Cells["A7:A10"].Style.Font.Bold = true;

        // Табличка документа
        ws.Cells["A12:K12"].Merge = true;
        ws.Cells["A12"].Value = "АКТ О ПРИЕМКЕ ВЫПОЛНЕННЫХ РАБОТ";
        ws.Cells["A12"].Style.Font.Bold = true;
        ws.Cells["A12"].Style.Font.Size = 13;
        ws.Cells["A12"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

        ws.Cells["E14"].Value = "Номер документа";
        ws.Cells["E14"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        ws.Cells["F14"].Value = "Дата составления";
        ws.Cells["F14"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        ws.Cells["G14:I14"].Merge = true;
        ws.Cells["G14"].Value = "Отчетный период";
        ws.Cells["G14:I14"].Style.Border.BorderAround(ExcelBorderStyle.Thin);

        ws.Cells["E15"].Value = selectedObject != null ? selectedObject.ContractNumber : "7";
        ws.Cells["E15"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        ws.Cells["F15"].Value = DateTime.Now.ToString("dd.MM.yyyy");
        ws.Cells["F15"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        ws.Cells["G15:I15"].Merge = true;
        ws.Cells["G15"].Value = $"{DateTime.Now:01.MM.yyyy} — {DateTime.Now:dd.MM.yyyy}";
        ws.Cells["G15:I15"].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        ws.Cells["E14:I15"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        ws.Cells["E14:I14"].Style.Font.Bold = true;

        // Шапка таблицы работ
        int row = 17;
        string[] ksHeaders = { "№ п/п", "Позиция по смете", "Наименование работ", "Ед. изм.", "Количество (объем)", "Цена за ед., руб.", "Стоимость, руб." };
        for (int i = 0; i < ksHeaders.Length; i++)
        {
            var cell = ws.Cells[row, i + 1];
            cell.Value = ksHeaders[i];
            cell.Style.Font.Bold = true;
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            cell.Style.Border.BorderAround(ExcelBorderStyle.Thin);
            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(235, 235, 235));
        }

        row++;
        int idx = 1;
        int dataStartRow = row;
        foreach (var item in items)
        {
            ws.Cells[row, 1].Value = idx;
            ws.Cells[row, 2].Value = $"п. {idx}";
            ws.Cells[row, 3].Value = item.Service?.Name;
            ws.Cells[row, 4].Value = item.Service?.Unit;
            ws.Cells[row, 5].Value = item.ActualVolume;
            ws.Cells[row, 5].Style.Numberformat.Format = "#,##0.00";
            ws.Cells[row, 6].Value = item.Service?.BasePrice;
            ws.Cells[row, 6].Style.Numberformat.Format = "#,##0.00";
            ws.Cells[row, 7].Value = item.Cost;
            ws.Cells[row, 7].Style.Numberformat.Format = "#,##0.00";

            ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 2].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 4].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

            for (int c = 1; c <= 7; c++) ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
            row++;
        }

        // Итоги с формулами
        ws.Cells[row, 1, row, 6].Merge = true;
        ws.Cells[row, 1].Value = "Итого прямые затраты по акту:";
        ws.Cells[row, 1].Style.Font.Bold = true;
        ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
        ws.Cells[row, 7].Formula = $"SUM(G{dataStartRow}:G{row - 1})";
        ws.Cells[row, 7].Calculate();
        ws.Cells[row, 7].Style.Font.Bold = true;
        ws.Cells[row, 7].Style.Numberformat.Format = "#,##0.00 ₽";
        for (int c = 1; c <= 7; c++) ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        row++;

        ws.Cells[row, 1, row, 6].Merge = true;
        ws.Cells[row, 1].Value = "НДС (20%):";
        ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
        ws.Cells[row, 7].Formula = $"ROUND(G{row - 1} * 0.20, 2)";
        ws.Cells[row, 7].Calculate();
        ws.Cells[row, 7].Style.Numberformat.Format = "#,##0.00 ₽";
        for (int c = 1; c <= 7; c++) ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        row++;

        ws.Cells[row, 1, row, 6].Merge = true;
        ws.Cells[row, 1].Value = "ВСЕГО ПО АКТУ С УЧЕТОМ НДС:";
        ws.Cells[row, 1].Style.Font.Bold = true;
        ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
        ws.Cells[row, 7].Formula = $"G{row - 2} + G{row - 1}";
        ws.Cells[row, 7].Calculate();
        ws.Cells[row, 7].Style.Font.Bold = true;
        ws.Cells[row, 7].Style.Numberformat.Format = "#,##0.00 ₽";
        for (int c = 1; c <= 7; c++) ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
        row += 2;

        // Блок подписей
        ws.Cells[row, 1].Value = "Сдал (Ответственный прораб):";
        ws.Cells[row, 2, row, 3].Merge = true;
        ws.Cells[row, 2].Value = selectedObject?.Employee != null ? selectedObject.Employee.FullName : "Иванов И.И.";
        ws.Cells[row, 4].Value = "________________ (подпись)";

        ws.Cells[row, 5].Value = "Принял (Заказчик):";
        ws.Cells[row, 6].Value = "Мухин С.С.";
        ws.Cells[row, 7].Value = "________________ (подпись)";
        ws.Cells[row, 1].Style.Font.Bold = true;
        ws.Cells[row, 5].Style.Font.Bold = true;

        ws.Cells[ws.Dimension.Address].AutoFitColumns();
        var bytes = await package.GetAsByteArrayAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Act_KS2_{selectedObject?.ContractNumber ?? "All"}_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    // 3. СЛОЖНЫЙ ОТЧЕТ №2: Журнал учета объектов и ответственных сотрудников (КС-6а)
    public async Task<IActionResult> ExportObjectsSummary()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        var objects = await _db.RepairObjects
            .Include(r => r.Employee)
            .Include(r => r.ChecklistItems)
            .OrderBy(r => r.Id)
            .ToListAsync();

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("Реестр объектов");

        // Заголовок
        ws.Cells["A1:G1"].Merge = true;
        ws.Cells["A1"].Value = "ЖУРНАЛ УЧЕТА РЕМОНТНЫХ ОБЪЕКТОВ И ЗАТРАТ (КС-6а)";
        ws.Cells["A1"].Style.Font.Bold = true;
        ws.Cells["A1"].Style.Font.Size = 13;
        ws.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        ws.Cells["A1"].Style.Fill.PatternType = ExcelFillStyle.Solid;
        ws.Cells["A1"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(225, 213, 231));

        ws.Cells["A3"].Value = "Организация:";
        ws.Cells["B3"].Value = "ООО «СтройКонтроль»";
        ws.Cells["A4"].Value = "Период контроля:";
        ws.Cells["B4"].Value = $"{DateTime.Now:MMMM yyyy} г.";
        ws.Cells["A3:A4"].Style.Font.Bold = true;

        // Шапка таблицы
        int row = 6;
        string[] headers = { "№ п/п", "Адрес объекта ремонта", "Договор подряда", "Площадь (м²)", "Ответственный прораб", "Статус", "Сумма выполненных работ (₽)" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cells[row, i + 1];
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            cell.Style.Border.BorderAround(ExcelBorderStyle.Thin);
            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(122, 90, 135));
            cell.Style.Font.Color.SetColor(System.Drawing.Color.White);
        }

        row++;
        int idx = 1;
        int dataStartRow = row;
        foreach (var obj in objects)
        {
            ws.Cells[row, 1].Value = idx++;
            ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 2].Value = obj.Address;
            ws.Cells[row, 3].Value = obj.ContractNumber;
            ws.Cells[row, 3].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            ws.Cells[row, 4].Value = obj.Area;
            ws.Cells[row, 4].Style.Numberformat.Format = "#,##0.00";
            ws.Cells[row, 5].Value = obj.Employee != null ? $"{obj.Employee.FullName} ({obj.Employee.Phone})" : "Не назначен";
            ws.Cells[row, 6].Value = obj.Status;
            ws.Cells[row, 6].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;

            // Суммируем фактически подтвержденные работы объекта
            decimal objSum = obj.ChecklistItems.Where(c => c.IsCompleted).Sum(c => c.Cost);
            ws.Cells[row, 7].Value = objSum;
            ws.Cells[row, 7].Style.Numberformat.Format = "#,##0.00";

            for (int c = 1; c <= 7; c++) ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
            row++;
        }

        // Итоговая строка с формулами Excel
        ws.Cells[row, 1, row, 3].Merge = true;
        ws.Cells[row, 1].Value = "ИТОГО ПО ВСЕМ ОБЪЕКТАМ:";
        ws.Cells[row, 1].Style.Font.Bold = true;
        ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;

        ws.Cells[row, 4].Formula = $"SUM(D{dataStartRow}:D{row - 1})";
        ws.Cells[row, 4].Calculate();
        ws.Cells[row, 4].Style.Font.Bold = true;
        ws.Cells[row, 4].Style.Numberformat.Format = "#,##0.00 м²";

        ws.Cells[row, 5, row, 6].Merge = true;
        ws.Cells[row, 7].Formula = $"SUM(G{dataStartRow}:G{row - 1})";
        ws.Cells[row, 7].Calculate();
        ws.Cells[row, 7].Style.Font.Bold = true;
        ws.Cells[row, 7].Style.Numberformat.Format = "#,##0.00 ₽";

        for (int c = 1; c <= 7; c++)
        {
            ws.Cells[row, c].Style.Border.BorderAround(ExcelBorderStyle.Thin);
            ws.Cells[row, c].Style.Fill.PatternType = ExcelFillStyle.Solid;
            ws.Cells[row, c].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(240, 240, 240));
        }

        row += 2;
        ws.Cells[row, 1].Value = "Отчет сформировал диспетчер:";
        ws.Cells[row, 3].Value = "Крамаренко Н.В.";
        ws.Cells[row, 5].Value = "________________ (подпись)";
        ws.Cells[row, 1].Style.Font.Bold = true;

        ws.Cells[ws.Dimension.Address].AutoFitColumns();
        var bytes = await package.GetAsByteArrayAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Journal_Objects_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}