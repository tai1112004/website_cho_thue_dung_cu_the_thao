using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace SportsEquipmentBorrowing.Models.ViewModels.Admin;

public class EquipmentFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn danh mục")]
    [Display(Name = "Danh mục")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã dụng cụ")]
    [MaxLength(50)]
    [Display(Name = "Mã dụng cụ")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên dụng cụ")]
    [MaxLength(150)]
    [Display(Name = "Tên dụng cụ")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    public string? ImageUrl { get; set; }

    [Display(Name = "Hình ảnh")]
    public IFormFile? ImageFile { get; set; }

    [Range(0, 100000, ErrorMessage = "Số lượng phải >= 0")]
    [Display(Name = "Số lượng khả dụng")]
    public int AvailableQuantity { get; set; }

    public int ReservedQuantity { get; set; }
    public int BorrowedQuantity { get; set; }

    [Range(0, 100000, ErrorMessage = "Số lượng phải >= 0")]
    [Display(Name = "Hư hỏng")]
    public int DamagedQuantity { get; set; }

    [Range(0, 100000, ErrorMessage = "Số lượng phải >= 0")]
    [Display(Name = "Bảo trì")]
    public int MaintenanceQuantity { get; set; }

    [Range(0, 100000, ErrorMessage = "Số lượng phải >= 0")]
    [Display(Name = "Thất lạc")]
    public int LostQuantity { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    [Display(Name = "Hiển thị cho người dùng")]
    public bool IsActive { get; set; } = true;
}
