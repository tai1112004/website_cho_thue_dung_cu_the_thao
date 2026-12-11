using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Models.ViewModels.Borrow;
using SportsEquipmentBorrowing.Services;

namespace SportsEquipmentBorrowing.Controllers;

[Authorize]
public class BorrowRequestsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBorrowService _borrowService;

    public BorrowRequestsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IBorrowService borrowService)
    {
        _context = context;
        _userManager = userManager;
        _borrowService = borrowService;
    }

    public async Task<IActionResult> MyRequests(BorrowStatus? status, int page = 1)
    {
        const int pageSize = 5;
        var userId = _userManager.GetUserId(User);
        var query = _context.BorrowRequests
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .Where(r => r.UserId == userId);

        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Status = status;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        var list = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int equipmentId)
    {
        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == equipmentId && e.IsActive && e.Category != null && e.Category.IsActive);

        if (equipment is null)
        {
            return NotFound();
        }

        return View(new CreateBorrowRequestViewModel
        {
            EquipmentId = equipment.Id,
            EquipmentName = equipment.Name,
            EquipmentCode = equipment.Code,
            AvailableQuantity = equipment.AvailableQuantity,
            Quantity = 1,
            BorrowDate = DateTime.Today,
            ExpectedReturnDate = DateTime.Today.AddDays(3)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBorrowRequestViewModel model)
    {
        var equipment = await _context.Equipments.FindAsync(model.EquipmentId);
        if (equipment is not null)
        {
            model.EquipmentName = equipment.Name;
            model.EquipmentCode = equipment.Code;
            model.AvailableQuantity = equipment.AvailableQuantity;
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userId = _userManager.GetUserId(User)!;
        var result = await _borrowService.CreateRequestAsync(userId, model);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = result.EntityId });
    }

    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User);
        var request = await _context.BorrowRequests
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.ReturnRecords)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

        if (request is null)
        {
            return NotFound();
        }

        return View(request);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var result = await _borrowService.CancelRequestAsync(id, userId);

        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestExtension(int id, DateTime newExpectedReturnDate, string? reason)
    {
        var userId = _userManager.GetUserId(User)!;
        var result = await _borrowService.RequestExtensionAsync(id, userId, newExpectedReturnDate, reason);

        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> QrCode(int id)
    {
        var userId = _userManager.GetUserId(User);
        var isInternal = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Staff);

        var request = await _context.BorrowRequests.FindAsync(id);
        if (request is null || (!isInternal && request.UserId != userId))
        {
            return NotFound();
        }

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(request.RequestCode, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(data);
        var bytes = qrCode.GetGraphic(8);

        return File(bytes, "image/png");
    }
}
