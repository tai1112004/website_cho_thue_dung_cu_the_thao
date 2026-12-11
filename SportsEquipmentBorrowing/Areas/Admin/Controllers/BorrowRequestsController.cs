using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
}
