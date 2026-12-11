using System.ComponentModel.DataAnnotations;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;

namespace SportsEquipmentBorrowing.Models.ViewModels.Borrow;

public class CreateBorrowRequestViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn dụng cụ")]
    [Display(Name = "Dụng cụ")]
    public int EquipmentId { get; set; }

    public string? EquipmentName { get; set; }
    public string? EquipmentCode { get; set; }
    public int AvailableQuantity { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập số lượng")]
    [Range(1, 10000, ErrorMessage = "Số lượng phải lớn hơn 0")]
    [Display(Name = "Số lượng mượn")]
    public int Quantity { get; set; } = 1;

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

public class HandoverViewModel
{
    public int BorrowRequestId { get; set; }

    [MaxLength(300)]
    [Display(Name = "Tình trạng dụng cụ trước khi bàn giao")]
    public string? ConditionBefore { get; set; }
}

public class ReturnItemViewModel
{
    public int BorrowRequestId { get; set; }
    public int BorrowDetailId { get; set; }

    [Range(0, 10000, ErrorMessage = "Số lượng không hợp lệ")]
    [Display(Name = "Trả tốt")]
    public int ReturnedGoodQty { get; set; }

    [Range(0, 10000, ErrorMessage = "Số lượng không hợp lệ")]
    [Display(Name = "Hư hỏng")]
    public int DamagedQty { get; set; }

    [Range(0, 10000, ErrorMessage = "Số lượng không hợp lệ")]
    [Display(Name = "Thất lạc / Mất")]
    public int LostQty { get; set; }

    [MaxLength(300)]
    [Display(Name = "Tình trạng thực tế khi nhận trả")]
    public string? ConditionAfter { get; set; }

    [MaxLength(500)]
    [Display(Name = "Ghi chú xử lý")]
    public string? Note { get; set; }
}

public record ServiceResult(bool Success, string Message, int? EntityId = null);
