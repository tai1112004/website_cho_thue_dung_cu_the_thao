using System.ComponentModel.DataAnnotations;

namespace SportsEquipmentBorrowing.Models.ViewModels.Borrow;

public class BorrowCartItem
{
    public int EquipmentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? CategoryName { get; set; }
    public int Quantity { get; set; }
    public int MaxAvailable { get; set; }
}

public class CheckoutCartViewModel
{
    public List<BorrowCartItem> Items { get; set; } = new();

    [Required(ErrorMessage = "Vui lòng chọn ngày mượn")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày mượn")]
    public DateTime BorrowDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Vui lòng chọn ngày dự kiến trả")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày dự kiến trả")]
    public DateTime ExpectedReturnDate { get; set; } = DateTime.Today.AddDays(3);

    [MaxLength(500)]
    [Display(Name = "Mục đích sử dụng")]
    public string? Purpose { get; set; }
}
