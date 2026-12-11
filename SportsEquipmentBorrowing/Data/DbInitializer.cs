using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;

namespace SportsEquipmentBorrowing.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await context.Database.MigrateAsync();

        string[] roles = [AppRoles.Admin, AppRoles.Staff, AppRoles.User];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await EnsureUserAsync(userManager, new ApplicationUser
        {
            UserName = "admin@sports.local",
            Email = "admin@sports.local",
            FullName = "Quản trị viên Hệ thống",
            UserCode = "AD001",
            Department = "Phòng Quản trị Thiết bị",
            PhoneNumber = "0901000001",
            EmailConfirmed = true,
            IsActive = true
        }, "Admin@123", AppRoles.Admin);

        await EnsureUserAsync(userManager, new ApplicationUser
        {
            UserName = "staff@sports.local",
            Email = "staff@sports.local",
            FullName = "Nhân viên Kho Dụng cụ",
            UserCode = "NV001",
            Department = "Kho Dụng cụ Thể thao",
            PhoneNumber = "0901000002",
            EmailConfirmed = true,
            IsActive = true
        }, "Staff@123", AppRoles.Staff);

        await EnsureUserAsync(userManager, new ApplicationUser
        {
            UserName = "user@sports.local",
            Email = "user@sports.local",
            FullName = "Nguyễn Văn An",
            UserCode = "SV001",
            Department = "Khoa Công nghệ Thông tin",
            PhoneNumber = "0901000003",
            EmailConfirmed = true,
            IsActive = true
        }, "User@123", AppRoles.User);

        if (!await context.Categories.AnyAsync())
        {
            var categories = new List<Category>
            {
                new() { Name = "Bóng đá", Description = "Bóng, khung thành mini, áo bib tập luyện" },
                new() { Name = "Cầu lông", Description = "Vợt cầu lông, ống cầu, lưới" },
                new() { Name = "Bóng rổ", Description = "Bóng rổ da, bóng rổ cao su" },
                new() { Name = "Điền kinh & Thể lực", Description = "Dây nhảy, cọc tiêu, thảm tập" }
            };
            context.Categories.AddRange(categories);
            await context.SaveChangesAsync();

            var bongDa = categories[0];
            var cauLong = categories[1];
            var bongRo = categories[2];
            var theLuc = categories[3];

            context.Equipments.AddRange(
                new Equipment
                {
                    CategoryId = bongDa.Id,
                    Code = "BD-001",
                    Name = "Bóng đá Động Lực số 5",
                    Description = "Bóng đá tiêu chuẩn thi đấu sân 11 và sân 7.",
                    TotalQuantity = 10,
                    AvailableQuantity = 8,
                    DamagedQuantity = 2
                },
                new Equipment
                {
                    CategoryId = bongDa.Id,
                    Code = "BD-002",
                    Name = "Áo Bib tập luyện (bộ 10 cái)",
                    Description = "Áo lưới phân biệt đội khi đấu tập.",
                    TotalQuantity = 6,
                    AvailableQuantity = 5,
                    MaintenanceQuantity = 1
                },
                new Equipment
                {
                    CategoryId = cauLong.Id,
                    Code = "CL-001",
                    Name = "Vợt cầu lông Yonex Astrox",
                    Description = "Vợt cầu lông khung carbon nhẹ.",
                    TotalQuantity = 12,
                    AvailableQuantity = 12
                },
                new Equipment
                {
                    CategoryId = bongRo.Id,
                    Code = "BR-001",
                    Name = "Bóng rổ Spalding số 7",
                    Description = "Bóng rổ da PU dùng cho sân trong nhà và ngoài trời.",
                    TotalQuantity = 8,
                    AvailableQuantity = 7,
                    LostQuantity = 1
                },
                new Equipment
                {
                    CategoryId = theLuc.Id,
                    Code = "TL-001",
                    Name = "Bộ cọc tiêu tập tốc độ (10 cái)",
                    Description = "Cọc tiêu nhựa dẻo dùng cho bài tập thể lực.",
                    TotalQuantity = 10,
                    AvailableQuantity = 10
                }
            );
            await context.SaveChangesAsync();
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser user,
        string password,
        string role)
    {
        var existing = await userManager.FindByEmailAsync(user.Email!);
        if (existing is null)
        {
            var result = await userManager.CreateAsync(user, password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, role);
            }
        }
    }
}
