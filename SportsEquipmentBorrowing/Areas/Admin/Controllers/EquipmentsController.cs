using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Models.ViewModels.Admin;
using SportsEquipmentBorrowing.Services;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Staff}")]
public class EquipmentsController : Controller
{
    private static readonly string[] AllowedImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxImageSizeBytes = 2 * 1024 * 1024;

    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly IAuditService _auditService;
    private readonly UserManager<ApplicationUser> _userManager;

    public EquipmentsController(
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

    public async Task<IActionResult> Index(string? search, int? categoryId, string? status, int page = 1)
    {
        const int pageSize = 5;

        var query = _context.Equipments
            .Include(e => e.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Name.Contains(term) || e.Code.Contains(term));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(e => e.CategoryId == categoryId.Value);
        }

        if (status == "available")
        {
            query = query.Where(e => e.AvailableQuantity > 0);
        }
        else if (status == "out")
        {
            query = query.Where(e => e.AvailableQuantity == 0);
        }
        else if (status == "issue")
        {
            query = query.Where(e => e.DamagedQuantity > 0 || e.MaintenanceQuantity > 0 || e.LostQuantity > 0);
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Categories = new SelectList(await _context.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name", categoryId);
        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.Status = status;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await PopulateCategoriesAsync();
        return View(new EquipmentFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EquipmentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCategoriesAsync(model.CategoryId);
            return View(model);
        }

        var normalizedCode = model.Code.Trim().ToUpperInvariant();
        if (await _context.Equipments.AnyAsync(e => e.Code == normalizedCode))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã dụng cụ này đã tồn tại.");
            await PopulateCategoriesAsync(model.CategoryId);
            return View(model);
        }

        var (imageUrl, imageError) = await SaveImageAsync(model.ImageFile);
        if (imageError is not null)
        {
            ModelState.AddModelError(nameof(model.ImageFile), imageError);
            await PopulateCategoriesAsync(model.CategoryId);
            return View(model);
        }

        var total = model.AvailableQuantity + model.DamagedQuantity + model.MaintenanceQuantity + model.LostQuantity;
        var equipment = new Equipment
        {
            CategoryId = model.CategoryId,
            Code = normalizedCode,
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            ImageUrl = imageUrl,
            AvailableQuantity = model.AvailableQuantity,
            DamagedQuantity = model.DamagedQuantity,
            MaintenanceQuantity = model.MaintenanceQuantity,
            LostQuantity = model.LostQuantity,
            TotalQuantity = total,
            IsActive = model.IsActive
        };

        _context.Equipments.Add(equipment);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Thêm dụng cụ thành công!";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var equipment = await _context.Equipments.FindAsync(id);
        if (equipment is null)
        {
            return NotFound();
        }

        await PopulateCategoriesAsync(equipment.CategoryId);
        return View(new EquipmentFormViewModel
        {
            Id = equipment.Id,
            CategoryId = equipment.CategoryId,
            Code = equipment.Code,
            Name = equipment.Name,
            Description = equipment.Description,
            ImageUrl = equipment.ImageUrl,
            AvailableQuantity = equipment.AvailableQuantity,
            ReservedQuantity = equipment.ReservedQuantity,
            BorrowedQuantity = equipment.BorrowedQuantity,
            DamagedQuantity = equipment.DamagedQuantity,
            MaintenanceQuantity = equipment.MaintenanceQuantity,
            LostQuantity = equipment.LostQuantity,
            RowVersion = equipment.RowVersion,
            IsActive = equipment.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EquipmentFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var equipment = await _context.Equipments.FindAsync(id);
        if (equipment is null)
        {
            return NotFound();
        }

        model.ImageUrl = equipment.ImageUrl;
        model.ReservedQuantity = equipment.ReservedQuantity;
        model.BorrowedQuantity = equipment.BorrowedQuantity;

        if (!ModelState.IsValid)
        {
            await PopulateCategoriesAsync(model.CategoryId);
            return View(model);
        }

        var normalizedCode = model.Code.Trim().ToUpperInvariant();
        if (await _context.Equipments.AnyAsync(e => e.Code == normalizedCode && e.Id != id))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã dụng cụ này đã tồn tại.");
            await PopulateCategoriesAsync(model.CategoryId);
            return View(model);
        }

        if (model.ImageFile is not null && model.ImageFile.Length > 0)
        {
            var (newImageUrl, imageError) = await SaveImageAsync(model.ImageFile);
            if (imageError is not null)
            {
                ModelState.AddModelError(nameof(model.ImageFile), imageError);
                await PopulateCategoriesAsync(model.CategoryId);
                return View(model);
            }
            DeleteOldImage(equipment.ImageUrl);
            equipment.ImageUrl = newImageUrl;
        }

        equipment.CategoryId = model.CategoryId;
        equipment.Code = normalizedCode;
        equipment.Name = model.Name.Trim();
        equipment.Description = model.Description?.Trim();
        equipment.AvailableQuantity = model.AvailableQuantity;
        equipment.DamagedQuantity = model.DamagedQuantity;
        equipment.MaintenanceQuantity = model.MaintenanceQuantity;
        equipment.LostQuantity = model.LostQuantity;
        equipment.TotalQuantity = equipment.AvailableQuantity + equipment.ReservedQuantity + equipment.BorrowedQuantity +
                                  equipment.DamagedQuantity + equipment.MaintenanceQuantity + equipment.LostQuantity;
        equipment.IsActive = model.IsActive;
        equipment.UpdatedAt = DateTime.UtcNow;

        _context.Entry(equipment).Property(e => e.RowVersion).OriginalValue = model.RowVersion;

        try
        {
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Cập nhật dụng cụ thành công!";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError(string.Empty, "Dữ liệu dụng cụ vừa được cập nhật bởi người khác. Vui lòng tải lại trang và thử lại.");
            await PopulateCategoriesAsync(model.CategoryId);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.BorrowDetails)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (equipment is null)
        {
            return NotFound();
        }

        if (equipment.BorrowDetails.Count > 0 || equipment.ReservedQuantity > 0 || equipment.BorrowedQuantity > 0)
        {
            TempData["ErrorMessage"] = $"Không thể xóa \"{equipment.Name}\" vì đã phát sinh giao dịch mượn trả. Hãy tắt trạng thái hiển thị thay thế.";
            return RedirectToAction(nameof(Index));
        }

        DeleteOldImage(equipment.ImageUrl);
        _context.Equipments.Remove(equipment);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã xóa dụng cụ.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustStock(int id, string actionType, int quantity, string? note)
    {
        if (quantity <= 0)
        {
            TempData["ErrorMessage"] = "Số lượng thao tác phải lớn hơn 0.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var equipment = await _context.Equipments.FindAsync(id);
        if (equipment is null)
        {
            return NotFound();
        }

        string actionLabel;
        switch (actionType)
        {
            case "available_to_maintenance":
                if (equipment.AvailableQuantity < quantity)
                {
                    TempData["ErrorMessage"] = $"Số lượng khả dụng hiện chỉ còn {equipment.AvailableQuantity}, không đủ để chuyển {quantity} sang bảo trì.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                equipment.AvailableQuantity -= quantity;
                equipment.MaintenanceQuantity += quantity;
                actionLabel = "Đưa khả dụng đi bảo trì";
                break;

            case "damaged_to_maintenance":
                if (equipment.DamagedQuantity < quantity)
                {
                    TempData["ErrorMessage"] = $"Số lượng hư hỏng hiện chỉ có {equipment.DamagedQuantity}, không đủ để chuyển {quantity} sang bảo trì.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                equipment.DamagedQuantity -= quantity;
                equipment.MaintenanceQuantity += quantity;
                actionLabel = "Đưa đồ hỏng đi bảo trì";
                break;

            case "maintenance_to_available":
                if (equipment.MaintenanceQuantity < quantity)
                {
                    TempData["ErrorMessage"] = $"Số lượng đang bảo trì hiện chỉ có {equipment.MaintenanceQuantity}.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                equipment.MaintenanceQuantity -= quantity;
                equipment.AvailableQuantity += quantity;
                actionLabel = "Hoàn tất bảo trì → Khả dụng";
                break;

            case "damaged_to_available":
                if (equipment.DamagedQuantity < quantity)
                {
                    TempData["ErrorMessage"] = $"Số lượng hư hỏng hiện chỉ có {equipment.DamagedQuantity}.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                equipment.DamagedQuantity -= quantity;
                equipment.AvailableQuantity += quantity;
                actionLabel = "Đã sửa đồ hỏng → Khả dụng";
                break;

            case "dispose_damaged":
                if (equipment.DamagedQuantity < quantity)
                {
                    TempData["ErrorMessage"] = $"Số lượng hư hỏng hiện chỉ có {equipment.DamagedQuantity}, không thể thanh lý {quantity}.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                equipment.DamagedQuantity -= quantity;
                equipment.TotalQuantity -= quantity;
                actionLabel = "Thanh lý dụng cụ hư hỏng";
                break;

            case "dispose_lost":
                if (equipment.LostQuantity < quantity)
                {
                    TempData["ErrorMessage"] = $"Số lượng thất lạc hiện chỉ có {equipment.LostQuantity}.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                equipment.LostQuantity -= quantity;
                equipment.TotalQuantity -= quantity;
                actionLabel = "Xóa sổ dụng cụ thất lạc";
                break;

            default:
                TempData["ErrorMessage"] = "Thao tác không hợp lệ.";
                return RedirectToAction(nameof(Edit), new { id });
        }

        equipment.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            var actorId = _userManager.GetUserId(User)!;
            var details = $"{actionLabel}: {equipment.Name} (SL: {quantity})" + (string.IsNullOrWhiteSpace(note) ? "" : $" — {note.Trim()}");
            await _auditService.LogAsync(actorId, "AdjustStock", "Equipment", equipment.Id.ToString(), details);

            TempData["SuccessMessage"] = $"Đã cập nhật: {details}";
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["ErrorMessage"] = "Xung đột cập nhật đồng thời. Vui lòng thử lại.";
        }

        return RedirectToAction(nameof(Edit), new { id });
    }

    private async Task PopulateCategoriesAsync(int? selectedId = null)
    {
        var categories = await _context.Categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();
        ViewBag.Categories = new SelectList(categories, "Id", "Name", selectedId);
    }

    private async Task<(string? Url, string? Error)> SaveImageAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return (null, null);
        }

        if (file.Length > MaxImageSizeBytes)
        {
            return (null, "Hình ảnh không được vượt quá 2MB.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension))
        {
            return (null, "Chỉ chấp nhận file ảnh (.jpg, .jpeg, .png, .webp).");
        }

        var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "equipments");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(uploadsFolder, fileName);

        await using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        return ($"/uploads/equipments/{fileName}", null);
    }

    private void DeleteOldImage(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl) || !imageUrl.StartsWith("/uploads/equipments/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var relativePath = imageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(_environment.WebRootPath, relativePath);
        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }
    }
}
