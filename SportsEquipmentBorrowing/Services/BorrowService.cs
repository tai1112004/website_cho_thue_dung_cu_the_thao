using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Hubs;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;
using SportsEquipmentBorrowing.Models.ViewModels.Borrow;

namespace SportsEquipmentBorrowing.Services;

public class BorrowService : IBorrowService
{
    private readonly ApplicationDbContext _context;
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly IEmailService _emailService;
    private readonly ILogger<BorrowService> _logger;

    public BorrowService(
        ApplicationDbContext context,
        IHubContext<NotificationHub> hubContext,
        IEmailService emailService,
        ILogger<BorrowService> logger)
    {
        _context = context;
        _hubContext = hubContext;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<ServiceResult> CreateRequestAsync(string userId, CreateBorrowRequestViewModel model)
    {
        var today = DateTime.Today;
        if (model.BorrowDate.Date < today)
        {
            return new ServiceResult(false, "Ngày mượn không được nhỏ hơn ngày hôm nay.");
        }

        if (model.ExpectedReturnDate.Date < model.BorrowDate.Date)
        {
            return new ServiceResult(false, "Ngày dự kiến trả phải lớn hơn hoặc bằng ngày mượn.");
        }

        var equipment = await _context.Equipments
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == model.EquipmentId && e.IsActive && e.Category != null && e.Category.IsActive);

        if (equipment is null)
        {
            return new ServiceResult(false, "Dụng cụ không tồn tại hoặc đã ngừng cho mượn.");
        }

        if (model.Quantity <= 0 || model.Quantity > equipment.AvailableQuantity)
        {
            return new ServiceResult(false, $"Số lượng mượn vượt quá số lượng khả dụng hiện có ({equipment.AvailableQuantity}).");
        }

        var requestCode = $"BR-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var request = new BorrowRequest
        {
            RequestCode = requestCode,
            UserId = userId,
            BorrowDate = model.BorrowDate.Date,
            ExpectedReturnDate = model.ExpectedReturnDate.Date,
            Status = BorrowStatus.Pending,
            Purpose = model.Purpose?.Trim(),
            BorrowDetails = new List<BorrowDetail>
            {
                new()
                {
                    EquipmentId = equipment.Id,
                    RequestedQuantity = model.Quantity
                }
            }
        };

        _context.BorrowRequests.Add(request);
        await _context.SaveChangesAsync();

        return new ServiceResult(true, $"Đã gửi yêu cầu mượn {requestCode} thành công!", request.Id);
    }

    public async Task<ServiceResult> CreateCartRequestAsync(string userId, CheckoutCartViewModel model)
    {
        if (model.Items.Count == 0)
        {
            return new ServiceResult(false, "Giỏ mượn đang trống.");
        }

        var today = DateTime.Today;
        if (model.BorrowDate.Date < today)
        {
            return new ServiceResult(false, "Ngày mượn không được nhỏ hơn ngày hôm nay.");
        }

        if (model.ExpectedReturnDate.Date < model.BorrowDate.Date)
        {
            return new ServiceResult(false, "Ngày dự kiến trả phải lớn hơn hoặc bằng ngày mượn.");
        }

        var groupedItems = model.Items
            .GroupBy(i => i.EquipmentId)
            .Select(g => new { EquipmentId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        var equipmentIds = groupedItems.Select(x => x.EquipmentId).ToList();
        var equipments = await _context.Equipments
            .Include(e => e.Category)
            .Where(e => equipmentIds.Contains(e.Id) && e.IsActive && e.Category != null && e.Category.IsActive)
            .ToDictionaryAsync(e => e.Id);

        var details = new List<BorrowDetail>();
        foreach (var item in groupedItems)
        {
            if (!equipments.TryGetValue(item.EquipmentId, out var equipment))
            {
                return new ServiceResult(false, "Một số dụng cụ trong giỏ không tồn tại hoặc đã ngừng cho mượn.");
            }

            if (item.Quantity <= 0 || item.Quantity > equipment.AvailableQuantity)
            {
                return new ServiceResult(false, $"Dụng cụ \"{equipment.Name}\" chỉ còn {equipment.AvailableQuantity} khả dụng (bạn chọn {item.Quantity}).");
            }

            details.Add(new BorrowDetail
            {
                EquipmentId = equipment.Id,
                RequestedQuantity = item.Quantity
            });
        }

        var requestCode = $"BR-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var request = new BorrowRequest
        {
            RequestCode = requestCode,
            UserId = userId,
            BorrowDate = model.BorrowDate.Date,
            ExpectedReturnDate = model.ExpectedReturnDate.Date,
            Status = BorrowStatus.Pending,
            Purpose = model.Purpose?.Trim(),
            BorrowDetails = details
        };

        _context.BorrowRequests.Add(request);
        await _context.SaveChangesAsync();

        return new ServiceResult(true, $"Đã gửi phiếu mượn {requestCode} gồm {details.Count} loại dụng cụ!", request.Id);
    }

    public async Task<ServiceResult> CancelRequestAsync(int requestId, string userId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var request = await _context.BorrowRequests
                .Include(r => r.BorrowDetails)
                .ThenInclude(d => d.Equipment)
                .FirstOrDefaultAsync(r => r.Id == requestId && r.UserId == userId);

            if (request is null)
            {
                return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
            }

            if (request.Status == BorrowStatus.Pending)
            {
                request.Status = BorrowStatus.Cancelled;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ServiceResult(true, "Đã hủy yêu cầu mượn.");
            }

            if (request.Status == BorrowStatus.Approved)
            {
                foreach (var detail in request.BorrowDetails)
                {
                    var equipment = detail.Equipment!;
                    equipment.ReservedQuantity -= detail.RequestedQuantity;
                    equipment.AvailableQuantity += detail.RequestedQuantity;
                    equipment.UpdatedAt = DateTime.UtcNow;
                }

                request.Status = BorrowStatus.Cancelled;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ServiceResult(true, "Đã hủy phiếu mượn và hoàn lại số lượng giữ chỗ.");
            }

            return new ServiceResult(false, "Chỉ có thể hủy phiếu khi đang chờ duyệt hoặc chưa nhận dụng cụ.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(false, "Dữ liệu vừa được cập nhật bởi thao tác khác. Vui lòng tải lại trang và thử lại.");
        }
    }

    public async Task<ServiceResult> ApproveRequestAsync(int requestId, string staffId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var request = await _context.BorrowRequests
                .Include(r => r.BorrowDetails)
                .ThenInclude(d => d.Equipment)
                .FirstOrDefaultAsync(r => r.Id == requestId);

            if (request is null)
            {
                return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
            }

            if (request.Status != BorrowStatus.Pending)
            {
                return new ServiceResult(false, "Chỉ có thể duyệt phiếu đang ở trạng thái Chờ duyệt.");
            }

            foreach (var detail in request.BorrowDetails)
            {
                var equipment = detail.Equipment!;
                if (equipment.AvailableQuantity < detail.RequestedQuantity)
                {
                    await transaction.RollbackAsync();
                    return new ServiceResult(false, $"Không đủ số lượng khả dụng cho \"{equipment.Name}\" (hiện còn {equipment.AvailableQuantity}, yêu cầu {detail.RequestedQuantity}).");
                }

                equipment.AvailableQuantity -= detail.RequestedQuantity;
                equipment.ReservedQuantity += detail.RequestedQuantity;
                equipment.UpdatedAt = DateTime.UtcNow;
            }

            request.Status = BorrowStatus.Approved;
            request.ApprovedById = staffId;
            request.ApprovedAt = DateTime.UtcNow;

            var notification = new Notification
            {
                UserId = request.UserId,
                BorrowRequestId = request.Id,
                Title = "Yêu cầu mượn đã được duyệt",
                Message = $"Phiếu mượn {request.RequestCode} đã được duyệt và giữ chỗ. Vui lòng đến nhận dụng cụ đúng ngày {request.BorrowDate:dd/MM/yyyy}.",
                Type = NotificationType.BorrowApproved
            };
            _context.Notifications.Add(notification);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            await PushRealtimeNotificationAsync(notification);

            return new ServiceResult(true, $"Đã duyệt và giữ chỗ cho phiếu {request.RequestCode}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(false, "Xung đột cập nhật tồn kho đồng thời. Vui lòng tải lại trang và thử lại.");
        }
    }

    public async Task<ServiceResult> RejectRequestAsync(int requestId, string staffId, string? reason)
    {
        var request = await _context.BorrowRequests.FindAsync(requestId);
        if (request is null)
        {
            return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
        }

        if (request.Status != BorrowStatus.Pending)
        {
            return new ServiceResult(false, "Chỉ có thể từ chối phiếu đang ở trạng thái Chờ duyệt.");
        }

        request.Status = BorrowStatus.Rejected;
        request.ApprovedById = staffId;
        request.ApprovedAt = DateTime.UtcNow;
        request.RejectReason = string.IsNullOrWhiteSpace(reason) ? "Không đáp ứng điều kiện mượn." : reason.Trim();

        var notification = new Notification
        {
            UserId = request.UserId,
            BorrowRequestId = request.Id,
            Title = "Yêu cầu mượn bị từ chối",
            Message = $"Phiếu mượn {request.RequestCode} đã bị từ chối. Lý do: {request.RejectReason}",
            Type = NotificationType.BorrowRejected
        };
        _context.Notifications.Add(notification);

        await _context.SaveChangesAsync();
        await PushRealtimeNotificationAsync(notification);
        return new ServiceResult(true, $"Đã từ chối phiếu {request.RequestCode}.");
    }

    public async Task<ServiceResult> ExpirePickupAsync(int requestId, string staffId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var request = await _context.BorrowRequests
                .Include(r => r.BorrowDetails)
                .ThenInclude(d => d.Equipment)
                .FirstOrDefaultAsync(r => r.Id == requestId);

            if (request is null)
            {
                return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
            }

            if (request.Status != BorrowStatus.Approved)
            {
                return new ServiceResult(false, "Chỉ có thể hủy giữ chỗ cho phiếu Đã duyệt chưa nhận đồ.");
            }

            foreach (var detail in request.BorrowDetails)
            {
                var equipment = detail.Equipment!;
                equipment.ReservedQuantity -= detail.RequestedQuantity;
                equipment.AvailableQuantity += detail.RequestedQuantity;
                equipment.UpdatedAt = DateTime.UtcNow;
            }

            request.Status = BorrowStatus.ExpiredPickup;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ServiceResult(true, $"Đã hủy giữ chỗ do quá hạn nhận đồ cho phiếu {request.RequestCode}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(false, "Xung đột cập nhật đồng thời. Vui lòng thử lại.");
        }
    }

    public async Task<ServiceResult> HandoverAsync(int requestId, string staffId, string? conditionBefore)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var request = await _context.BorrowRequests
                .Include(r => r.BorrowDetails)
                .ThenInclude(d => d.Equipment)
                .FirstOrDefaultAsync(r => r.Id == requestId);

            if (request is null)
            {
                return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
            }

            if (request.Status != BorrowStatus.Approved)
            {
                return new ServiceResult(false, "Chỉ có thể bàn giao phiếu đã được duyệt.");
            }

            foreach (var detail in request.BorrowDetails)
            {
                var equipment = detail.Equipment!;
                if (equipment.ReservedQuantity < detail.RequestedQuantity)
                {
                    await transaction.RollbackAsync();
                    return new ServiceResult(false, $"Số lượng giữ chỗ của \"{equipment.Name}\" không hợp lệ.");
                }

                equipment.ReservedQuantity -= detail.RequestedQuantity;
                equipment.BorrowedQuantity += detail.RequestedQuantity;
                equipment.UpdatedAt = DateTime.UtcNow;

                detail.ConditionBefore = string.IsNullOrWhiteSpace(conditionBefore)
                    ? "Bình thường"
                    : conditionBefore.Trim();
            }

            request.Status = BorrowStatus.Borrowed;
            request.HandoverById = staffId;
            request.HandoverAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ServiceResult(true, $"Đã xác nhận bàn giao dụng cụ cho phiếu {request.RequestCode}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(false, "Xung đột cập nhật đồng thời. Vui lòng tải lại trang và thử lại.");
        }
    }

    public async Task<ServiceResult> ReturnAsync(ReturnItemViewModel model, string staffId)
    {
        var totalThisReturn = model.ReturnedGoodQty + model.DamagedQty + model.LostQty;
        if (totalThisReturn <= 0)
        {
            return new ServiceResult(false, "Tổng số lượng trả (tốt + hỏng + mất) phải lớn hơn 0.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var request = await _context.BorrowRequests
                .Include(r => r.BorrowDetails)
                .ThenInclude(d => d.Equipment)
                .Include(r => r.BorrowDetails)
                .ThenInclude(d => d.ReturnRecords)
                .FirstOrDefaultAsync(r => r.Id == model.BorrowRequestId);

            if (request is null)
            {
                return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
            }

            if (request.Status != BorrowStatus.Borrowed && request.Status != BorrowStatus.Overdue)
            {
                return new ServiceResult(false, "Phiếu mượn không ở trạng thái Đang mượn hoặc Quá hạn.");
            }

            var detail = request.BorrowDetails.FirstOrDefault(d => d.Id == model.BorrowDetailId);
            if (detail is null || detail.Equipment is null)
            {
                return new ServiceResult(false, "Không tìm thấy chi tiết dụng cụ cần trả.");
            }

            var alreadyReturned = detail.ReturnRecords.Sum(r => r.ReturnedGoodQty + r.DamagedQty + r.LostQty);
            var remaining = detail.RequestedQuantity - alreadyReturned;

            if (totalThisReturn > remaining)
            {
                return new ServiceResult(false, $"Số lượng trả ({totalThisReturn}) vượt quá số lượng còn đang mượn ({remaining}).");
            }

            var equipment = detail.Equipment;
            equipment.BorrowedQuantity -= totalThisReturn;
            equipment.AvailableQuantity += model.ReturnedGoodQty;
            equipment.DamagedQuantity += model.DamagedQty;
            equipment.LostQuantity += model.LostQty;
            equipment.UpdatedAt = DateTime.UtcNow;

            var now = DateTime.UtcNow;
            var isLate = now.Date > request.ExpectedReturnDate.Date;

            var record = new ReturnRecord
            {
                BorrowDetailId = detail.Id,
                ReceivedById = staffId,
                ReturnedGoodQty = model.ReturnedGoodQty,
                DamagedQty = model.DamagedQty,
                LostQty = model.LostQty,
                IsLate = isLate,
                ConditionAfter = string.IsNullOrWhiteSpace(model.ConditionAfter) ? "Đã kiểm tra" : model.ConditionAfter.Trim(),
                Note = model.Note?.Trim(),
                ReturnedAt = now
            };
            _context.ReturnRecords.Add(record);
            detail.ReturnRecords.Add(record);

            var allDetailsReturned = request.BorrowDetails.All(d =>
                d.ReturnRecords.Sum(r => r.ReturnedGoodQty + r.DamagedQty + r.LostQty) >= d.RequestedQuantity);

            Notification? returnNotification = null;
            if (allDetailsReturned)
            {
                request.ActualReturnDate = now;
                var hasIssue = request.BorrowDetails
                    .SelectMany(d => d.ReturnRecords)
                    .Any(r => r.DamagedQty > 0 || r.LostQty > 0 || r.IsLate);

                request.Status = hasIssue ? BorrowStatus.ReturnedWithIssue : BorrowStatus.Returned;

                returnNotification = new Notification
                {
                    UserId = request.UserId,
                    BorrowRequestId = request.Id,
                    Title = "Đã xác nhận trả dụng cụ",
                    Message = $"Phiếu mượn {request.RequestCode} đã hoàn tất tiếp nhận trả dụng cụ.",
                    Type = NotificationType.ReturnConfirmed
                };
                _context.Notifications.Add(returnNotification);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (returnNotification is not null)
            {
                await PushRealtimeNotificationAsync(returnNotification);
            }

            return new ServiceResult(true, $"Đã tiếp nhận trả {totalThisReturn} dụng cụ cho phiếu {request.RequestCode}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(false, "Xung đột cập nhật tồn kho đồng thời. Vui lòng tải lại trang và thử lại.");
        }
    }

    private async Task PushRealtimeNotificationAsync(Notification notification)
    {
        var unreadCount = await _context.Notifications.CountAsync(n => n.UserId == notification.UserId && !n.IsRead);
        await _hubContext.Clients.User(notification.UserId).SendAsync("ReceiveNotification", new
        {
            id = notification.Id,
            title = notification.Title,
            message = notification.Message,
            unreadCount,
            url = notification.BorrowRequestId.HasValue
                ? $"/BorrowRequests/Details/{notification.BorrowRequestId.Value}"
                : "/Notifications"
        });

        try
        {
            var user = await _context.Users.FindAsync(notification.UserId);
            if (!string.IsNullOrWhiteSpace(user?.Email))
            {
                var htmlBody = $"<p>Xin chào <strong>{user.FullName}</strong>,</p><p>{notification.Message}</p><p><em>Hệ thống Quản lý Mượn Dụng cụ Thể thao — SportGear</em></p>";
                await _emailService.SendEmailAsync(user.Email, $"[SportGear] {notification.Title}", htmlBody);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send email notification for user {UserId}", notification.UserId);
        }
    }

    public async Task<ServiceResult> RequestExtensionAsync(int requestId, string userId, DateTime newDate, string? reason)
    {
        var request = await _context.BorrowRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.UserId == userId);
        if (request is null)
        {
            return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
        }

        if (request.Status != BorrowStatus.Borrowed)
        {
            return new ServiceResult(false, "Chỉ có thể gửi yêu cầu gia hạn khi phiếu đang ở trạng thái Đang mượn.");
        }

        if (request.ExtensionStatus == ExtensionStatus.Pending)
        {
            return new ServiceResult(false, "Phiếu này đang có yêu cầu gia hạn chờ nhân viên xử lý.");
        }

        if (newDate.Date <= request.ExpectedReturnDate.Date)
        {
            return new ServiceResult(false, $"Ngày gia hạn mới phải lớn hơn hạn trả hiện tại ({request.ExpectedReturnDate:dd/MM/yyyy}).");
        }

        request.RequestedExtensionDate = newDate.Date;
        request.ExtensionReason = string.IsNullOrWhiteSpace(reason) ? "Cần thêm thời gian sử dụng" : reason.Trim();
        request.ExtensionStatus = ExtensionStatus.Pending;

        await _context.SaveChangesAsync();
        return new ServiceResult(true, $"Đã gửi yêu cầu gia hạn đến ngày {newDate:dd/MM/yyyy}.");
    }

    public async Task<ServiceResult> ApproveExtensionAsync(int requestId, string staffId, DateTime? customNewDate = null)
    {
        var request = await _context.BorrowRequests.FindAsync(requestId);
        if (request is null)
        {
            return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
        }

        if (request.Status != BorrowStatus.Borrowed && request.Status != BorrowStatus.Overdue)
        {
            return new ServiceResult(false, "Chỉ có thể gia hạn cho phiếu Đang mượn hoặc Quá hạn.");
        }

        var targetDate = (customNewDate ?? request.RequestedExtensionDate)?.Date;
        if (targetDate is null || targetDate.Value <= request.ExpectedReturnDate.Date)
        {
            return new ServiceResult(false, $"Ngày gia hạn mới phải lớn hơn hạn trả hiện tại ({request.ExpectedReturnDate:dd/MM/yyyy}).");
        }

        request.ExpectedReturnDate = targetDate.Value;
        request.RequestedExtensionDate = targetDate.Value;
        request.ExtensionStatus = ExtensionStatus.Approved;
        request.IsDueSoonNotified = false;
        request.IsOverdueNotified = false;

        if (request.Status == BorrowStatus.Overdue && targetDate.Value >= DateTime.Today)
        {
            request.Status = BorrowStatus.Borrowed;
        }

        var notification = new Notification
        {
            UserId = request.UserId,
            BorrowRequestId = request.Id,
            Title = "Gia hạn ngày trả thành công",
            Message = $"Phiếu mượn {request.RequestCode} đã được gia hạn hạn trả mới đến ngày {targetDate.Value:dd/MM/yyyy}.",
            Type = NotificationType.System
        };
        _context.Notifications.Add(notification);

        await _context.SaveChangesAsync();
        await PushRealtimeNotificationAsync(notification);

        return new ServiceResult(true, $"Đã gia hạn phiếu {request.RequestCode} đến ngày {targetDate.Value:dd/MM/yyyy}.");
    }

    public async Task<ServiceResult> RejectExtensionAsync(int requestId, string staffId, string? note)
    {
        var request = await _context.BorrowRequests.FindAsync(requestId);
        if (request is null)
        {
            return new ServiceResult(false, "Không tìm thấy phiếu mượn.");
        }

        if (request.ExtensionStatus != ExtensionStatus.Pending)
        {
            return new ServiceResult(false, "Phiếu không có yêu cầu gia hạn đang chờ duyệt.");
        }

        request.ExtensionStatus = ExtensionStatus.Rejected;
        var reasonText = string.IsNullOrWhiteSpace(note) ? "Không thể gia hạn thêm." : note.Trim();

        var notification = new Notification
        {
            UserId = request.UserId,
            BorrowRequestId = request.Id,
            Title = "Yêu cầu gia hạn bị từ chối",
            Message = $"Yêu cầu gia hạn cho phiếu {request.RequestCode} đã bị từ chối. Lý do: {reasonText}",
            Type = NotificationType.System
        };
        _context.Notifications.Add(notification);

        await _context.SaveChangesAsync();
        await PushRealtimeNotificationAsync(notification);

        return new ServiceResult(true, $"Đã từ chối yêu cầu gia hạn của phiếu {request.RequestCode}.");
    }
}
