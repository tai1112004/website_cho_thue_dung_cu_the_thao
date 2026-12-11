using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace SportsEquipmentBorrowing.Models.ViewModels.Account;

public class ProfileViewModel
{
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
    [MaxLength(100)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(30)]
    [Display(Name = "Mã SV / Nhân viên")]
    public string? UserCode { get; set; }

    [MaxLength(100)]
    [Display(Name = "Khoa / Phòng ban")]
    public string? Department { get; set; }

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
    [Display(Name = "Số điện thoại")]
    public string? PhoneNumber { get; set; }

    public string? AvatarUrl { get; set; }

    [Display(Name = "Ảnh đại diện mới")]
    public IFormFile? AvatarFile { get; set; }
}
