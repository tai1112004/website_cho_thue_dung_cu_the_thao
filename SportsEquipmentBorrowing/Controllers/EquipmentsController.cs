using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;

namespace SportsEquipmentBorrowing.Controllers;

public class EquipmentsController : Controller
{
    private readonly ApplicationDbContext _context;

    public EquipmentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, string? availability, int page = 1)
    {
        const int pageSize = 8;

        var query = _context.Equipments
            .Include(e => e.Category)
            .Where(e => e.IsActive && e.Category != null && e.Category.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Name.Contains(term) || e.Code.Contains(term));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(e => e.CategoryId == categoryId.Value);
        }

        if (availability == "available")
        {
            query = query.Where(e => e.AvailableQuantity > 0);
        }
        else if (availability == "out")
        {
            query = query.Where(e => e.AvailableQuantity == 0);
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Categories = new SelectList(
            await _context.Categories.Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync(),
            "Id", "Name", categoryId);
        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.Availability = availability;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = totalCount;

        var items = await query
            .OrderBy(e => e.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Details(int id)
    {
        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == id && e.IsActive && e.Category != null && e.Category.IsActive);

        if (equipment is null)
        {
            return NotFound();
        }

        return View(equipment);
    }
}
