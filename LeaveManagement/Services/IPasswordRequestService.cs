using LeaveManagement.DTO;

namespace LeaveManagement.Services
{
    public interface IPasswordRequestService
    {
        Task CreateForgotRequestAsync(string username);

        Task<List<PasswordRequestListDTO>> GetRequestsAsync(string? status);

        Task ApproveAsync(int requestId, int adminId, ApprovePasswordRequestDTO dto);

        Task RejectAsync(int requestId, int adminId, RejectPasswordRequestDTO dto);
    }
}
