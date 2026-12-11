using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Models.ViewModels.Admin;
using SportsEquipmentBorrowing.Services;

namespace SportsEquipmentBorrowing.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;
    private readonly IAuditService _auditService;

    public UsersController(UserManager<ApplicationUser> userManager, ApplicationDbContext context, IAuditService auditService)
    {
        _userManager = userManager;
        _context = context;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index(string? search, string? role, int page = 1)
    {
        const int pageSize = 5;
        var usersQuery = _context.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            usersQuery = usersQuery.Where(u =>
                u.FullName.Contains(term) ||
                (u.Email != null && u.Email.Contains(term)) ||
                (u.UserCode != null && u.UserCode.Contains(term)));
        }

        var users = await usersQuery.OrderByDescending(u => u.CreatedAt).ToListAsync();
        var list = new List<UserListItemViewModel>(users.Count);

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var primaryRole = roles.FirstOrDefault() ?? AppRoles.User;

            if (!string.IsNullOrEmpty(role) && primaryRole != role)
            {
                continue;
            }

            list.Add(new UserListItemViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                UserCode = user.UserCode,
                Department = user.Department,
                PhoneNumber = user.PhoneNumber,
                Role = primaryRole,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }

        var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Search = search;
        ViewBag.Role = role;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        var paged = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return View(paged);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CreateUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var allowedRoles = new[] { AppRoles.Admin, AppRoles.Staff, AppRoles.User };
        if (!allowedRoles.Contains(model.Role))
        {
            ModelState.AddModelError(nameof(model.Role), "Vai trò không hợp lệ.");
            return View(model);
        }

        var normalizedCode = model.UserCode.Trim().ToUpperInvariant();
        if (await _context.Users.AnyAsync(u => u.UserCode == normalizedCode))
        {
            ModelState.AddModelError(nameof(model.UserCode), "Mã sinh viên / nhân viên này đã tồn tại.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            UserCode = normalizedCode,
            Department = model.Department?.Trim(),
            PhoneNumber = model.PhoneNumber?.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);
        await _auditService.LogAsync(_userManager.GetUserId(User)!, "CreateUser", "User", user.Id, $"Tạo tài khoản {user.Email} ({model.Role})");
        TempData["SuccessMessage"] = $"Đã tạo tài khoản {user.Email} với vai trò {model.Role}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateRole(string id, string newRole)
    {
        var allowedRoles = new[] { AppRoles.Admin, AppRoles.Staff, AppRoles.User };
        if (!allowedRoles.Contains(newRole))
        {
            TempData["ErrorMessage"] = "Vai trò không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var currentUserId = _userManager.GetUserId(User);
        if (id == currentUserId && newRole != AppRoles.Admin)
        {
            TempData["ErrorMessage"] = "Bạn không thể tự hạ quyền của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, newRole);
        await _userManager.UpdateSecurityStampAsync(user);
        await _auditService.LogAsync(currentUserId!, "UpdateRole", "User", user.Id, $"Đổi vai trò {user.Email} thành {newRole}");

        TempData["SuccessMessage"] = $"Đã cập nhật vai trò cho {user.FullName} thành {newRole}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (id == currentUserId)
        {
            TempData["ErrorMessage"] = "Bạn không thể tự khóa tài khoản của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);

        if (!user.IsActive)
        {
            await _userManager.UpdateSecurityStampAsync(user);
            await _auditService.LogAsync(currentUserId!, "LockUser", "User", user.Id, $"Khóa tài khoản {user.Email}");
            TempData["SuccessMessage"] = $"Đã khóa tài khoản {user.Email} và vô hiệu hóa phiên đăng nhập.";
        }
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _auditService.LogAsync(currentUserId!, "UnlockUser", "User", user.Id, $"Mở khóa tài khoản {user.Email}");
            TempData["SuccessMessage"] = $"Đã mở khóa tài khoản {user.Email}.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return View(new ResetUserPasswordViewModel
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetUserPasswordViewModel model)
    {
        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user is null)
        {
            return NotFound();
        }

        model.FullName = user.FullName;
        model.Email = user.Email ?? string.Empty;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.UpdateSecurityStampAsync(user);
        await _auditService.LogAsync(_userManager.GetUserId(User)!, "ResetPassword", "User", user.Id, $"Đặt lại mật khẩu cho {user.Email}");

        TempData["SuccessMessage"] = $"Đã đặt lại mật khẩu mới cho tài khoản {user.Email}.";
        return RedirectToAction(nameof(Index));
    }
}
