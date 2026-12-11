using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.ViewModels.Borrow;
using SportsEquipmentBorrowing.Services;

namespace SportsEquipmentBorrowing.Controllers;

[Authorize]
public class BorrowCartController : Controller
{
    public const string CartSessionKey = "BorrowCart";

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBorrowService _borrowService;

    public BorrowCartController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IBorrowService borrowService)
    {
        _context = context;
        _userManager = userManager;
        _borrowService = borrowService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var items = await RefreshCartFromDbAsync();
        return View(new CheckoutCartViewModel
        {
            Items = items,
            BorrowDate = DateTime.Today,
            ExpectedReturnDate = DateTime.Today.AddDays(3)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int equipmentId, int quantity = 1, string? returnUrl = null)
    {
        var (success, message, _) = await TryAddToCartAsync(equipmentId, quantity);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToSafeUrl(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAjax(int equipmentId, int quantity = 1)
    {
        var (success, message, cartCount) = await TryAddToCartAsync(equipmentId, quantity);
        return Json(new { success, message, cartCount });
    }

    private async Task<(bool Success, string Message, int CartCount)> TryAddToCartAsync(int equipmentId, int quantity)
    {
        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == equipmentId && e.IsActive && e.Category != null && e.Category.IsActive);

        var cart = GetCart();
        var currentTotal = cart.Sum(c => c.Quantity);

        if (equipment is null)
        {
            return (false, "Dụng cụ không tồn tại hoặc đã ngừng cho mượn.", currentTotal);
        }

        if (equipment.AvailableQuantity <= 0)
        {
            return (false, $"Dụng cụ \"{equipment.Name}\" hiện đã hết số lượng khả dụng.", currentTotal);
        }

        if (quantity <= 0)
        {
            quantity = 1;
        }

        var existing = cart.FirstOrDefault(c => c.EquipmentId == equipmentId);
        var newQty = (existing?.Quantity ?? 0) + quantity;

        if (newQty > equipment.AvailableQuantity)
        {
            return (false, $"Không thể thêm: \"{equipment.Name}\" chỉ còn {equipment.AvailableQuantity} khả dụng (trong giỏ đã có {existing?.Quantity ?? 0}).", currentTotal);
        }

        if (existing is not null)
        {
            existing.Quantity = newQty;
            existing.MaxAvailable = equipment.AvailableQuantity;
        }
        else
        {
            cart.Add(new BorrowCartItem
            {
                EquipmentId = equipment.Id,
                Code = equipment.Code,
                Name = equipment.Name,
                ImageUrl = equipment.ImageUrl,
                CategoryName = equipment.Category?.Name,
                Quantity = quantity,
                MaxAvailable = equipment.AvailableQuantity
            });
        }

        SaveCart(cart);
        return (true, $"Đã thêm {quantity} \"{equipment.Name}\" vào giỏ mượn.", cart.Sum(c => c.Quantity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int equipmentId, int quantity)
    {
        var cart = GetCart();
        var item = cart.FirstOrDefault(c => c.EquipmentId == equipmentId);
        if (item is null)
        {
            return RedirectToAction(nameof(Index));
        }

        if (quantity <= 0)
        {
            cart.Remove(item);
            SaveCart(cart);
            return RedirectToAction(nameof(Index));
        }

        var equipment = await _context.Equipments.FindAsync(equipmentId);
        if (equipment is null || !equipment.IsActive)
        {
            cart.Remove(item);
            SaveCart(cart);
            TempData["ErrorMessage"] = "Dụng cụ không còn khả dụng.";
            return RedirectToAction(nameof(Index));
        }

        if (quantity > equipment.AvailableQuantity)
        {
            TempData["ErrorMessage"] = $"\"{equipment.Name}\" chỉ còn {equipment.AvailableQuantity} khả dụng.";
            return RedirectToAction(nameof(Index));
        }

        item.Quantity = quantity;
        item.MaxAvailable = equipment.AvailableQuantity;
        SaveCart(cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Remove(int equipmentId)
    {
        var cart = GetCart();
        cart.RemoveAll(c => c.EquipmentId == equipmentId);
        SaveCart(cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        HttpContext.Session.Remove(CartSessionKey);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutCartViewModel model)
    {
        var items = await RefreshCartFromDbAsync();
        model.Items = items;

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), model);
        }

        var userId = _userManager.GetUserId(User)!;
        var result = await _borrowService.CreateCartRequestAsync(userId, model);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(nameof(Index), model);
        }

        HttpContext.Session.Remove(CartSessionKey);
        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction("Details", "BorrowRequests", new { id = result.EntityId });
    }

    private List<BorrowCartItem> GetCart()
    {
        var json = HttpContext.Session.GetString(CartSessionKey);
        if (string.IsNullOrEmpty(json))
        {
            return new List<BorrowCartItem>();
        }
        return JsonSerializer.Deserialize<List<BorrowCartItem>>(json) ?? new List<BorrowCartItem>();
    }

    private void SaveCart(List<BorrowCartItem> cart)
    {
        HttpContext.Session.SetString(CartSessionKey, JsonSerializer.Serialize(cart));
    }

    private async Task<List<BorrowCartItem>> RefreshCartFromDbAsync()
    {
        var cart = GetCart();
        if (cart.Count == 0)
        {
            return cart;
        }

        var ids = cart.Select(c => c.EquipmentId).ToList();
        var equipments = await _context.Equipments
            .Include(e => e.Category)
            .Where(e => ids.Contains(e.Id) && e.IsActive)
            .ToDictionaryAsync(e => e.Id);

        var refreshed = new List<BorrowCartItem>();
        foreach (var item in cart)
        {
            if (equipments.TryGetValue(item.EquipmentId, out var eq))
            {
                item.Name = eq.Name;
                item.Code = eq.Code;
                item.ImageUrl = eq.ImageUrl;
                item.CategoryName = eq.Category?.Name;
                item.MaxAvailable = eq.AvailableQuantity;
                refreshed.Add(item);
            }
        }

        SaveCart(refreshed);
        return refreshed;
    }

    private IActionResult RedirectToSafeUrl(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }
        return RedirectToAction("Index", "Equipments");
    }
}
