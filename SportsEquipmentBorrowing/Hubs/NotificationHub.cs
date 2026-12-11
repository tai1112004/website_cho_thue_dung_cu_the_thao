using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SportsEquipmentBorrowing.Hubs;

[Authorize]
public class NotificationHub : Hub
{
}
