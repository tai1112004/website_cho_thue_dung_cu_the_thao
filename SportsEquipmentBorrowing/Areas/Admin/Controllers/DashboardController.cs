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
using SportsEquipmentBorrowing.Models.ViewModels.Admin;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Staff}")]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string period = "month")
    {
        var today = DateTime.Today;
        var vm = new DashboardViewModel
        {
            Period = period is "day" or "year" ? period : "month",
            TotalEquipmentTypes = await _context.Equipments.CountAsync(),
            TotalQuantity = await _context.Equipments.SumAsync(e => (int?)e.TotalQuantity) ?? 0,
            AvailableQuantity = await _context.Equipments.SumAsync(e => (int?)e.AvailableQuantity) ?? 0,
            ReservedQuantity = await _context.Equipments.SumAsync(e => (int?)e.ReservedQuantity) ?? 0,
            BorrowedQuantity = await _context.Equipments.SumAsync(e => (int?)e.BorrowedQuantity) ?? 0,
            MaintenanceQuantity = await _context.Equipments.SumAsync(e => (int?)e.MaintenanceQuantity) ?? 0,
            DamagedQuantity = await _context.Equipments.SumAsync(e => (int?)e.DamagedQuantity) ?? 0,
            LostQuantity = await _context.Equipments.SumAsync(e => (int?)e.LostQuantity) ?? 0,
            PendingRequestsCount = await _context.BorrowRequests.CountAsync(r => r.Status == BorrowStatus.Pending),
            OverdueRequestsCount = await _context.BorrowRequests.CountAsync(r =>
                r.Status == BorrowStatus.Overdue ||
                (r.Status == BorrowStatus.Borrowed && r.ExpectedReturnDate < today)),
            TotalUsersCount = await _context.Users.CountAsync(),
            ActiveUsersCount = await _context.Users.CountAsync(u => u.IsActive),
            LockedUsersCount = await _context.Users.CountAsync(u => !u.IsActive),
            BorrowingUsersCount = await _context.BorrowRequests
                .Where(r => r.Status == BorrowStatus.Borrowed || r.Status == BorrowStatus.Overdue)
                .Select(r => r.UserId)
                .Distinct()
                .CountAsync(),
            OverdueUsersCount = await _context.BorrowRequests
                .Where(r => r.Status == BorrowStatus.Overdue ||
                            (r.Status == BorrowStatus.Borrowed && r.ExpectedReturnDate < today))
                .Select(r => r.UserId)
                .Distinct()
                .CountAsync()
        };

        var allRequests = await _context.BorrowRequests
            .Select(r => r.BorrowDate)
            .ToListAsync();

        if (vm.Period == "day")
        {
            for (var i = 13; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                vm.TrendLabels.Add(date.ToString("dd/MM"));
                vm.TrendCounts.Add(allRequests.Count(d => d.Date == date));
            }
        }
        else if (vm.Period == "year")
        {
            for (var y = today.Year - 4; y <= today.Year; y++)
            {
                vm.TrendLabels.Add(y.ToString());
                vm.TrendCounts.Add(allRequests.Count(d => d.Year == y));
            }
        }
        else
        {
            for (var m = 1; m <= 12; m++)
            {
                vm.TrendLabels.Add($"T{m}");
                vm.TrendCounts.Add(allRequests.Count(d => d.Year == today.Year && d.Month == m));
            }
        }

        var topEquipments = await _context.BorrowDetails
            .Include(d => d.Equipment)
            .GroupBy(d => d.Equipment!.Name)
            .Select(g => new { Name = g.Key, TotalBorrowed = g.Sum(x => x.RequestedQuantity) })
            .OrderByDescending(x => x.TotalBorrowed)
            .Take(5)
            .ToListAsync();

        vm.TopEquipmentLabels = topEquipments.Select(x => x.Name).ToList();
        vm.TopEquipmentCounts = topEquipments.Select(x => x.TotalBorrowed).ToList();

        var userRequests = await _context.BorrowRequests
            .Include(r => r.User)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.ReturnRecords)
            .Where(r => r.User != null)
            .ToListAsync();

        vm.TopBorrowers = userRequests
            .Where(r => r.Status != BorrowStatus.Rejected && r.Status != BorrowStatus.Cancelled && r.Status != BorrowStatus.ExpiredPickup)
            .GroupBy(r => r.User!)
            .Select(g => new TopBorrowerItem
            {
                FullName = g.Key.FullName,
                UserCode = g.Key.UserCode,
                Department = g.Key.Department,
                TotalRequests = g.Count(),
                TotalBorrowedQuantity = g.SelectMany(r => r.BorrowDetails).Sum(d => d.RequestedQuantity)
            })
            .OrderByDescending(x => x.TotalBorrowedQuantity)
            .ThenByDescending(x => x.TotalRequests)
            .Take(5)
            .ToList();

        vm.ViolationUsers = userRequests
            .GroupBy(r => r.User!)
            .Select(g => new ViolationUserItem
            {
                UserId = g.Key.Id,
                FullName = g.Key.FullName,
                UserCode = g.Key.UserCode,
                Email = g.Key.Email,
                IsActive = g.Key.IsActive,
                CurrentOverdueCount = g.Count(r => r.Status == BorrowStatus.Overdue || (r.Status == BorrowStatus.Borrowed && r.ExpectedReturnDate < today)),
                LateCount = g.SelectMany(r => r.BorrowDetails).SelectMany(d => d.ReturnRecords).Count(rr => rr.IsLate),
                DamagedQty = g.SelectMany(r => r.BorrowDetails).SelectMany(d => d.ReturnRecords).Sum(rr => rr.DamagedQty),
                LostQty = g.SelectMany(r => r.BorrowDetails).SelectMany(d => d.ReturnRecords).Sum(rr => rr.LostQty)
            })
            .Where(x => x.CurrentOverdueCount > 0 || x.LateCount > 0 || x.DamagedQty > 0 || x.LostQty > 0)
            .OrderByDescending(x => x.CurrentOverdueCount)
            .ThenByDescending(x => x.LostQty)
            .ThenByDescending(x => x.DamagedQty)
            .ThenByDescending(x => x.LateCount)
            .Take(10)
            .ToList();

        return View(vm);
    }

    public async Task<IActionResult> ExportExcel()
    {
        var (exporterName, exporterEmail, exporterRole) = await GetExporterInfoAsync();
        var equipments = await _context.Equipments
            .Include(e => e.Category)
            .OrderBy(e => e.Code)
            .ToListAsync();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("ThongKeDungCu");

        sheet.Cell(1, 1).Value = "SPORTGEAR — HỆ THỐNG QUẢN LÝ MƯỢN DỤNG CỤ THỂ THAO";
        sheet.Range(1, 1, 1, 10).Merge().Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(XLColor.FromHtml("#0f766e"));
        sheet.Cell(2, 1).Value = "BÁO CÁO TỒN KHO DỤNG CỤ THỂ THAO";
        sheet.Range(2, 1, 2, 10).Merge().Style.Font.SetBold().Font.SetFontSize(12);
        sheet.Cell(3, 1).Value = $"Người xuất: {exporterName} ({exporterEmail}) | Vai trò: {exporterRole} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}";
        sheet.Range(3, 1, 3, 10).Merge().Style.Font.SetFontSize(10).Font.SetFontColor(XLColor.DimGray);

        string[] headers = ["Mã", "Tên dụng cụ", "Danh mục", "Tổng", "Khả dụng", "Giữ chỗ", "Đang mượn", "Bảo trì", "Hư hỏng", "Thất lạc"];
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = sheet.Cell(5, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.SetBold();
            cell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
        }

        var row = 6;
        foreach (var e in equipments)
        {
            sheet.Cell(row, 1).Value = e.Code;
            sheet.Cell(row, 2).Value = e.Name;
            sheet.Cell(row, 3).Value = e.Category?.Name ?? "";
            sheet.Cell(row, 4).Value = e.TotalQuantity;
            sheet.Cell(row, 5).Value = e.AvailableQuantity;
            sheet.Cell(row, 6).Value = e.ReservedQuantity;
            sheet.Cell(row, 7).Value = e.BorrowedQuantity;
            sheet.Cell(row, 8).Value = e.MaintenanceQuantity;
            sheet.Cell(row, 9).Value = e.DamagedQuantity;
            sheet.Cell(row, 10).Value = e.LostQuantity;
            row++;
        }

        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"SportGear_BaoCaoDungCu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }

    public async Task<IActionResult> ExportPdf()
    {
        var (exporterName, exporterEmail, exporterRole) = await GetExporterInfoAsync();
        var equipments = await _context.Equipments
            .Include(e => e.Category)
            .OrderBy(e => e.Code)
            .ToListAsync();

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
                    col.Item().Text("BÁO CÁO TỒN KHO DỤNG CỤ THỂ THAO").FontSize(16).Bold().FontColor("#0f766e");
                    col.Item().Text($"Người xuất: {exporterName} ({exporterEmail})  ·  Vai trò: {exporterRole}  ·  Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(65);
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(2);
                        columns.ConstantColumn(45);
                        columns.ConstantColumn(55);
                        columns.ConstantColumn(50);
                        columns.ConstantColumn(60);
                        columns.ConstantColumn(50);
                        columns.ConstantColumn(55);
                        columns.ConstantColumn(55);
                    });

                    table.Header(header =>
                    {
                        string[] cols = ["Mã", "Tên dụng cụ", "Danh mục", "Tổng", "Khả dụng", "Giữ chỗ", "Đang mượn", "Bảo trì", "Hư hỏng", "Thất lạc"];
                        foreach (var c in cols)
                        {
                            header.Cell().Background("#0f766e").Padding(5).Text(c).Bold().FontColor(Colors.White);
                        }
                    });

                    foreach (var e in equipments)
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(e.Code);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(e.Name);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(e.Category?.Name ?? "");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.TotalQuantity.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.AvailableQuantity.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.ReservedQuantity.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.BorrowedQuantity.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.MaintenanceQuantity.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.DamagedQuantity.ToString());
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignCenter().Text(e.LostQuantity.ToString());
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

        return File(pdfBytes, "application/pdf", $"SportGear_BaoCaoDungCu_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }

    private async Task<(string FullName, string Email, string Role)> GetExporterInfoAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return (User.Identity?.Name ?? "Hệ thống", "", "N/A");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var roleLabel = roles.Count > 0 ? string.Join(", ", roles) : "N/A";
        return (user.FullName, user.Email ?? "", roleLabel);
    }
}
