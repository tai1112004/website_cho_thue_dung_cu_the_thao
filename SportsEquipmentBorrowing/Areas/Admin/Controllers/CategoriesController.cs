using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Models.ViewModels.Admin;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Staff}")]
public class CategoriesController : Controller
{
    private readonly ApplicationDbContext _context;

    public CategoriesController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int page = 1)
    {
        const int pageSize = 5;
        var query = _context.Categories.Include(c => c.Equipments).AsQueryable();

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        var categories = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return View(categories);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CategoryFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedName = model.Name.Trim();
        if (await _context.Categories.AnyAsync(c => c.Name == normalizedName))
        {
            ModelState.AddModelError(nameof(model.Name), "Tên danh mục này đã tồn tại.");
            return View(model);
        }

        _context.Categories.Add(new Category
        {
            Name = normalizedName,
            Description = model.Description?.Trim(),
            IsActive = model.IsActive
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Thêm danh mục thành công!";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        return View(new CategoryFormViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            IsActive = category.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoryFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var category = await _context.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        var normalizedName = model.Name.Trim();
        if (await _context.Categories.AnyAsync(c => c.Name == normalizedName && c.Id != id))
        {
            ModelState.AddModelError(nameof(model.Name), "Tên danh mục này đã tồn tại.");
            return View(model);
        }

        category.Name = normalizedName;
        category.Description = model.Description?.Trim();
        category.IsActive = model.IsActive;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Cập nhật danh mục thành công!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _context.Categories
            .Include(c => c.Equipments)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (category is null)
        {
            return NotFound();
        }

        if (category.Equipments.Count > 0)
        {
            TempData["ErrorMessage"] = $"Không thể xóa danh mục \"{category.Name}\" vì đang có {category.Equipments.Count} dụng cụ thuộc danh mục này. Bạn có thể tắt trạng thái hoạt động thay thế.";
            return RedirectToAction(nameof(Index));
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Đã xóa danh mục.";
        return RedirectToAction(nameof(Index));
    }
}
