using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Services;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public class BackupsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly IAuditService _auditService;
    private readonly UserManager<ApplicationUser> _userManager;

    public BackupsController(
        ApplicationDbContext context,
        IWebHostEnvironment environment,
        IAuditService auditService,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _environment = environment;
        _auditService = auditService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.UsersCount = await _context.Users.CountAsync();
        ViewBag.CategoriesCount = await _context.Categories.CountAsync();
        ViewBag.EquipmentsCount = await _context.Equipments.CountAsync();
        ViewBag.BorrowRequestsCount = await _context.BorrowRequests.CountAsync();
        ViewBag.AuditLogsCount = await _context.AuditLogs.CountAsync();

        var uploadsPath = Path.Combine(_environment.WebRootPath, "uploads");
        var uploadFiles = Directory.Exists(uploadsPath)
            ? Directory.GetFiles(uploadsPath, "*.*", SearchOption.AllDirectories)
                .Where(f => !Path.GetFileName(f).Equals(".gitkeep", StringComparison.OrdinalIgnoreCase))
                .ToArray()
            : Array.Empty<string>();

        ViewBag.UploadFilesCount = uploadFiles.Length;
        ViewBag.UploadSizeKb = Math.Round(uploadFiles.Sum(f => new FileInfo(f).Length) / 1024.0, 1);

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DownloadZip()
    {
        var snapshot = new
        {
            ExportedAt = DateTime.UtcNow,
            Project = "SportGear",
            Users = await _context.Users.Select(u => new
            {
                u.Id, u.FullName, u.Email, u.UserCode, u.Department, u.PhoneNumber, u.IsActive, u.CreatedAt
            }).ToListAsync(),
            Categories = await _context.Categories.ToListAsync(),
            Equipments = await _context.Equipments.Select(e => new
            {
                e.Id, e.CategoryId, e.Code, e.Name, e.Description, e.ImageUrl,
                e.TotalQuantity, e.AvailableQuantity, e.ReservedQuantity, e.BorrowedQuantity,
                e.DamagedQuantity, e.MaintenanceQuantity, e.LostQuantity, e.IsActive, e.CreatedAt
            }).ToListAsync(),
            BorrowRequests = await _context.BorrowRequests.Select(r => new
            {
                r.Id, r.RequestCode, r.UserId, r.BorrowDate, r.ExpectedReturnDate, r.ActualReturnDate,
                r.Status, r.Purpose, r.RejectReason, r.ExtensionStatus, r.RequestedExtensionDate, r.ExtensionReason,
                r.CreatedAt
            }).ToListAsync(),
            BorrowDetails = await _context.BorrowDetails.Select(d => new
            {
                d.Id, d.BorrowRequestId, d.EquipmentId, d.RequestedQuantity, d.ConditionBefore
            }).ToListAsync(),
            ReturnRecords = await _context.ReturnRecords.Select(rr => new
            {
                rr.Id, rr.BorrowDetailId, rr.ReceivedById, rr.ReturnedGoodQty, rr.DamagedQty, rr.LostQty,
                rr.IsLate, rr.ConditionAfter, rr.Note, rr.ReturnedAt
            }).ToListAsync(),
            AuditLogs = await _context.AuditLogs.OrderByDescending(a => a.CreatedAt).Take(1000).ToListAsync()
        };

        var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var jsonEntry = archive.CreateEntry("database_snapshot.json", CompressionLevel.Optimal);
            await using (var entryStream = jsonEntry.Open())
            await using (var writer = new StreamWriter(entryStream, Encoding.UTF8))
            {
                await writer.WriteAsync(json);
            }

            var uploadsPath = Path.Combine(_environment.WebRootPath, "uploads");
            if (Directory.Exists(uploadsPath))
            {
                foreach (var file in Directory.GetFiles(uploadsPath, "*.*", SearchOption.AllDirectories))
                {
                    if (Path.GetFileName(file).Equals(".gitkeep", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var relativePath = Path.GetRelativePath(uploadsPath, file).Replace('\\', '/');
                    archive.CreateEntryFromFile(file, $"uploads/{relativePath}", CompressionLevel.Optimal);
                }
            }
        }

        var actorId = _userManager.GetUserId(User)!;
        await _auditService.LogAsync(actorId, "DownloadBackup", "System", null, "Tải gói sao lưu dữ liệu & ảnh upload (.zip)");

        return File(memoryStream.ToArray(), "application/zip", $"SportGear_Backup_{DateTime.Now:yyyyMMdd_HHmm}.zip");
    }
}
