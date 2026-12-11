using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Enums;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public class AuditLogsController : Controller
{
    private readonly ApplicationDbContext _context;

    public AuditLogsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(string? search, string? entity, int page = 1)
    {
        const int pageSize = 8;
        var query = _context.AuditLogs
            .Include(a => a.Actor)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                a.Action.Contains(term) ||
                (a.Details != null && a.Details.Contains(term)) ||
                (a.Actor != null && a.Actor.FullName.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(entity))
        {
            query = query.Where(a => a.EntityName == entity);
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Search = search;
        ViewBag.Entity = entity;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        var logs = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return View(logs);
    }
}
