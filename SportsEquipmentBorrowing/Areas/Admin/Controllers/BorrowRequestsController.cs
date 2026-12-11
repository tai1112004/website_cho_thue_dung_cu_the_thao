using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Models.ViewModels.Borrow;
using SportsEquipmentBorrowing.Services;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Staff}")]
public class BorrowRequestsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBorrowService _borrowService;
    private readonly IAuditService _auditService;

    public BorrowRequestsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IBorrowService borrowService,
        IAuditService auditService)
    {
        _context = context;
        _userManager = userManager;
        _borrowService = borrowService;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index(string? search, BorrowStatus? status, int page = 1)
    {
        const int pageSize = 5;

        var query = _context.BorrowRequests
            .Include(r => r.User)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.RequestCode.Contains(term) ||
                (r.User != null && (r.User.FullName.Contains(term) || (r.User.UserCode != null && r.User.UserCode.Contains(term)))));
        }

        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = totalCount;

        var list = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return View(list);
    }

    [HttpGet]
    public IActionResult ScanQr()
    {
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> FindByCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập hoặc quét mã phiếu mượn.";
            return RedirectToAction(nameof(ScanQr));
        }

        var normalized = code.Trim();
        var request = await _context.BorrowRequests.FirstOrDefaultAsync(r => r.RequestCode == normalized);
        if (request is null)
        {
            TempData["ErrorMessage"] = $"Không tìm thấy phiếu mượn có mã \"{normalized}\".";
            return RedirectToAction(nameof(ScanQr));
        }

        return RedirectToAction(nameof(Details), new { id = request.Id });
    }

    public async Task<IActionResult> Overdue()
    {
        var today = DateTime.Today;
        var list = await _context.BorrowRequests
            .Include(r => r.User)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .Where(r => r.Status == BorrowStatus.Overdue ||
                        (r.Status == BorrowStatus.Borrowed && r.ExpectedReturnDate < today))
            .OrderBy(r => r.ExpectedReturnDate)
            .ToListAsync();

        return View(list);
    }

    public async Task<IActionResult> Details(int id)
    {
        var request = await _context.BorrowRequests
            .Include(r => r.User)
            .Include(r => r.ApprovedBy)
            .Include(r => r.HandoverBy)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.ReturnRecords)
            .ThenInclude(rr => rr.ReceivedBy)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (request is null)
        {
            return NotFound();
        }

        return View(request);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.ApproveRequestAsync(id, staffId);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "Approve", "BorrowRequest", id.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? reason)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.RejectRequestAsync(id, staffId, reason);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "Reject", "BorrowRequest", id.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExpirePickup(int id)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.ExpirePickupAsync(id, staffId);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "ExpirePickup", "BorrowRequest", id.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Handover(HandoverViewModel model)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.HandoverAsync(model.BorrowRequestId, staffId, model.ConditionBefore);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "Handover", "BorrowRequest", model.BorrowRequestId.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.BorrowRequestId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(ReturnItemViewModel model)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.ReturnAsync(model, staffId);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "Return", "BorrowRequest", model.BorrowRequestId.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.BorrowRequestId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveExtension(int id, DateTime? customNewDate)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.ApproveExtensionAsync(id, staffId, customNewDate);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "ExtendDueDate", "BorrowRequest", id.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectExtension(int id, string? note)
    {
        var staffId = _userManager.GetUserId(User)!;
        var result = await _borrowService.RejectExtensionAsync(id, staffId, note);
        if (result.Success)
        {
            await _auditService.LogAsync(staffId, "RejectExtension", "BorrowRequest", id.ToString(), result.Message);
        }
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> ExportOverdueExcel()
    {
        var today = DateTime.Today;
        var (exporterName, exporterEmail, exporterRole) = await GetExporterInfoAsync();
        var overdueList = await GetOverdueRequestsAsync(today);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("QuaHanTra");

        sheet.Cell(1, 1).Value = "SPORTGEAR — HỆ THỐNG QUẢN LÝ MƯỢN DỤNG CỤ THỂ THAO";
        sheet.Range(1, 1, 1, 7).Merge().Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(XLColor.FromHtml("#0f766e"));
        sheet.Cell(2, 1).Value = "DANH SÁCH PHIẾU MƯỢN QUÁ HẠN TRẢ";
        sheet.Range(2, 1, 2, 7).Merge().Style.Font.SetBold().Font.SetFontSize(12).Font.SetFontColor(XLColor.Red);
        sheet.Cell(3, 1).Value = $"Người xuất: {exporterName} ({exporterEmail}) | Vai trò: {exporterRole} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}";
        sheet.Range(3, 1, 3, 7).Merge().Style.Font.SetFontSize(10).Font.SetFontColor(XLColor.DimGray);

        string[] headers = ["Mã phiếu", "Người mượn", "Mã SV/NV", "Liên hệ", "Dụng cụ mượn", "Hạn trả", "Số ngày trễ"];
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = sheet.Cell(5, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.SetBold();
            cell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
        }

        var row = 6;
        foreach (var req in overdueList)
        {
            var daysLate = (today - req.ExpectedReturnDate.Date).Days;
            var itemsText = string.Join(", ", req.BorrowDetails.Select(d => $"{d.Equipment?.Name} (x{d.RequestedQuantity})"));

            sheet.Cell(row, 1).Value = req.RequestCode;
            sheet.Cell(row, 2).Value = req.User?.FullName ?? "";
            sheet.Cell(row, 3).Value = req.User?.UserCode ?? "";
            sheet.Cell(row, 4).Value = $"{req.User?.PhoneNumber} / {req.User?.Email}";
            sheet.Cell(row, 5).Value = itemsText;
            sheet.Cell(row, 6).Value = req.ExpectedReturnDate.ToString("dd/MM/yyyy");
            sheet.Cell(row, 7).Value = daysLate;
            row++;
        }

        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"SportGear_QuaHanTra_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    public async Task<IActionResult> ExportOverduePdf()
    {
        var today = DateTime.Today;
        var (exporterName, exporterEmail, exporterRole) = await GetExporterInfoAsync();
        var overdueList = await GetOverdueRequestsAsync(today);

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(25);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("SPORTGEAR — HỆ THỐNG QUẢN LÝ MƯỢN DỤNG CỤ THỂ THAO").FontSize(10).Bold().FontColor("#0f172a");
                    col.Item().Text("DANH SÁCH PHIẾU MƯỢN QUÁ HẠN TRẢ").FontSize(16).Bold().FontColor(Colors.Red.Darken2);
                    col.Item().Text($"Người xuất: {exporterName} ({exporterEmail})  ·  Vai trò: {exporterRole}  ·  Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(110);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(3);
                        columns.ConstantColumn(75);
                        columns.ConstantColumn(65);
                    });

                    table.Header(header =>
                    {
                        string[] cols = ["Mã phiếu", "Người mượn", "Liên hệ", "Dụng cụ mượn", "Hạn trả", "Quá hạn"];
                        foreach (var c in cols)
                        {
                            header.Cell().Background("#b91c1c").Padding(5).Text(c).Bold().FontColor(Colors.White);
                        }
                    });

                    foreach (var req in overdueList)
                    {
                        var daysLate = (today - req.ExpectedReturnDate.Date).Days;
                        var itemsText = string.Join(", ", req.BorrowDetails.Select(d => $"{d.Equipment?.Name} (x{d.RequestedQuantity})"));

                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(req.RequestCode);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{req.User?.FullName} ({req.User?.UserCode})");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{req.User?.PhoneNumber}\n{req.User?.Email}");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(itemsText);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(req.ExpectedReturnDate.ToString("dd/MM/yyyy"));
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text($"{daysLate} ngày");
                    }
                });

                page.Footer().AlignRight().Text(x =>
                {
                    x.Span("Trang ");
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();

        return File(pdfBytes, "application/pdf", $"SportGear_QuaHanTra_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    private Task<List<BorrowRequest>> GetOverdueRequestsAsync(DateTime today)
    {
        return _context.BorrowRequests
            .Include(r => r.User)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .Where(r => r.Status == BorrowStatus.Overdue ||
                        (r.Status == BorrowStatus.Borrowed && r.ExpectedReturnDate < today))
            .OrderBy(r => r.ExpectedReturnDate)
            .ToListAsync();
    }

    private async Task<(string FullName, string Email, string Role)> GetExporterInfoAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return (User.Identity?.Name ?? "Hệ thống", "", "N/A");
        }
        var roles = await _userManager.GetRolesAsync(user);
        return (user.FullName, user.Email ?? "", roles.Count > 0 ? string.Join(", ", roles) : "N/A");
    }
}
