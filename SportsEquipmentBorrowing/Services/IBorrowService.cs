using SportsEquipmentBorrowing.Models.ViewModels.Borrow;

namespace SportsEquipmentBorrowing.Services;

public interface IBorrowService
{
    Task<ServiceResult> CreateRequestAsync(string userId, CreateBorrowRequestViewModel model);
    Task<ServiceResult> CreateCartRequestAsync(string userId, CheckoutCartViewModel model);
    Task<ServiceResult> CancelRequestAsync(int requestId, string userId);
    Task<ServiceResult> ApproveRequestAsync(int requestId, string staffId);
    Task<ServiceResult> RejectRequestAsync(int requestId, string staffId, string? reason);
    Task<ServiceResult> ExpirePickupAsync(int requestId, string staffId);
    Task<ServiceResult> HandoverAsync(int requestId, string staffId, string? conditionBefore);
    Task<ServiceResult> ReturnAsync(ReturnItemViewModel model, string staffId);
    Task<ServiceResult> RequestExtensionAsync(int requestId, string userId, DateTime newDate, string? reason);
    Task<ServiceResult> ApproveExtensionAsync(int requestId, string staffId, DateTime? customNewDate = null);
    Task<ServiceResult> RejectExtensionAsync(int requestId, string staffId, string? note);
}
