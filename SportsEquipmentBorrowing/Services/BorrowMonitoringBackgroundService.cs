using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Data;
using SportsEquipmentBorrowing.Hubs;
using SportsEquipmentBorrowing.Models.Entities;
using SportsEquipmentBorrowing.Models.Enums;

namespace SportsEquipmentBorrowing.Services;

public class BorrowMonitoringBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<BorrowMonitoringBackgroundService> _logger;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    public BorrowMonitoringBackgroundService(
        IServiceScopeFactory scopeFactory,
        IHubContext<NotificationHub> hubContext,
        ILogger<BorrowMonitoringBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBorrowMonitoringAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error occurred while monitoring borrow requests.");
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    public async Task ProcessBorrowMonitoringAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var today = DateTime.Today;

        await ExpireUnpickedRequestsAsync(context, today, cancellationToken);
        await MarkAndNotifyOverdueAsync(context, emailService, today, cancellationToken);
        await NotifyDueSoonAsync(context, emailService, today, cancellationToken);
    }

    private async Task ExpireUnpickedRequestsAsync(ApplicationDbContext context, DateTime today, CancellationToken ct)
    {
        var expiredApproved = await context.BorrowRequests
            .Include(r => r.BorrowDetails)
            .ThenInclude(d => d.Equipment)
            .Where(r => r.Status == BorrowStatus.Approved && r.BorrowDate < today)
            .ToListAsync(ct);

        foreach (var req in expiredApproved)
        {
            await using var tx = await context.Database.BeginTransactionAsync(ct);
            try
            {
                foreach (var detail in req.BorrowDetails)
                {
                    if (detail.Equipment is not null)
                    {
                        detail.Equipment.ReservedQuantity -= detail.RequestedQuantity;
                        detail.Equipment.AvailableQuantity += detail.RequestedQuantity;
                        detail.Equipment.UpdatedAt = DateTime.UtcNow;
                    }
                }

                req.Status = BorrowStatus.ExpiredPickup;
                var notification = new Notification
                {
                    UserId = req.UserId,
                    BorrowRequestId = req.Id,
                    Title = "Phiếu mượn đã hết hạn nhận",
                    Message = $"Phiếu mượn {req.RequestCode} đã quá ngày hẹn nhận ({req.BorrowDate:dd/MM/yyyy}) nên hệ thống đã tự động hủy giữ chỗ.",
                    Type = NotificationType.System
                };
                context.Notifications.Add(notification);

                await context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                await PushRealtimeAsync(context, notification, ct);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex, "Concurrency conflict expiring pickup for request {RequestCode}", req.RequestCode);
            }
        }
    }

    private async Task MarkAndNotifyOverdueAsync(ApplicationDbContext context, IEmailService emailService, DateTime today, CancellationToken ct)
    {
        var overdueRequests = await context.BorrowRequests
            .Include(r => r.User)
            .Where(r => (r.Status == BorrowStatus.Borrowed || r.Status == BorrowStatus.Overdue)
                        && r.ExpectedReturnDate < today)
            .ToListAsync(ct);

        if (overdueRequests.Count == 0)
        {
            return;
        }

        var createdNotifications = new List<Notification>();
        var newlyNotified = new List<BorrowRequest>();
        foreach (var req in overdueRequests)
        {
            if (req.Status == BorrowStatus.Borrowed)
            {
                req.Status = BorrowStatus.Overdue;
            }

            if (!req.IsOverdueNotified)
            {
                req.IsOverdueNotified = true;
                newlyNotified.Add(req);
                var notification = new Notification
                {
                    UserId = req.UserId,
                    BorrowRequestId = req.Id,
                    Title = "Cảnh báo quá hạn trả dụng cụ",
                    Message = $"Phiếu mượn {req.RequestCode} đã quá hạn trả ({req.ExpectedReturnDate:dd/MM/yyyy}). Vui lòng hoàn trả dụng cụ sớm nhất.",
                    Type = NotificationType.Overdue
                };
                createdNotifications.Add(notification);
                context.Notifications.Add(notification);
            }
        }

        await context.SaveChangesAsync(ct);

        foreach (var notification in createdNotifications)
        {
            await PushRealtimeAsync(context, notification, ct);
        }

        foreach (var req in newlyNotified)
        {
            if (!string.IsNullOrWhiteSpace(req.User?.Email))
            {
                await emailService.SendEmailAsync(
                    req.User.Email,
                    $"[SportGear] Cảnh báo quá hạn trả phiếu {req.RequestCode}",
                    $"<p>Xin chào <strong>{req.User.FullName}</strong>,</p><p>Phiếu mượn <strong>{req.RequestCode}</strong> đã quá hạn trả ({req.ExpectedReturnDate:dd/MM/yyyy}). Vui lòng hoàn trả dụng cụ cho phòng quản lý sớm nhất.</p>",
                    ct);
            }
        }
    }

    private async Task NotifyDueSoonAsync(ApplicationDbContext context, IEmailService emailService, DateTime today, CancellationToken ct)
    {
        var tomorrow = today.AddDays(1);
        var dueSoonRequests = await context.BorrowRequests
            .Include(r => r.User)
            .Where(r => r.Status == BorrowStatus.Borrowed
                        && !r.IsDueSoonNotified
                        && r.ExpectedReturnDate >= today
                        && r.ExpectedReturnDate <= tomorrow)
            .ToListAsync(ct);

        if (dueSoonRequests.Count == 0)
        {
            return;
        }

        var createdNotifications = new List<Notification>();
        foreach (var req in dueSoonRequests)
        {
            req.IsDueSoonNotified = true;
            var notification = new Notification
            {
                UserId = req.UserId,
                BorrowRequestId = req.Id,
                Title = "Nhắc nhở sắp đến hạn trả",
                Message = $"Phiếu mượn {req.RequestCode} sắp đến hạn trả vào ngày {req.ExpectedReturnDate:dd/MM/yyyy}.",
                Type = NotificationType.DueSoon
            };
            createdNotifications.Add(notification);
            context.Notifications.Add(notification);
        }

        await context.SaveChangesAsync(ct);

        foreach (var notification in createdNotifications)
        {
            await PushRealtimeAsync(context, notification, ct);
        }

        foreach (var req in dueSoonRequests)
        {
            if (!string.IsNullOrWhiteSpace(req.User?.Email))
            {
                await emailService.SendEmailAsync(
                    req.User.Email,
                    $"[SportGear] Nhắc hạn trả phiếu {req.RequestCode}",
                    $"<p>Xin chào <strong>{req.User.FullName}</strong>,</p><p>Phiếu mượn <strong>{req.RequestCode}</strong> sắp đến hạn trả vào ngày <strong>{req.ExpectedReturnDate:dd/MM/yyyy}</strong>.</p>",
                    ct);
            }
        }
    }

    private async Task PushRealtimeAsync(ApplicationDbContext context, Notification notification, CancellationToken ct)
    {
        var unreadCount = await context.Notifications.CountAsync(n => n.UserId == notification.UserId && !n.IsRead, ct);
        await _hubContext.Clients.User(notification.UserId).SendAsync("ReceiveNotification", new
        {
            id = notification.Id,
            title = notification.Title,
            message = notification.Message,
            unreadCount,
            url = notification.BorrowRequestId.HasValue
                ? $"/BorrowRequests/Details/{notification.BorrowRequestId.Value}"
                : "/Notifications"
        }, ct);
    }
}
