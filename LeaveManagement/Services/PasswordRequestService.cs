using LeaveManagement.Data;
using LeaveManagement.DTO;
using LeaveManagement.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Services
{
    public class PasswordRequestService : IPasswordRequestService
    {
        private readonly AppDbContext _db;
        private readonly PasswordHasher<Loginusers> _passwordHasher;

        public PasswordRequestService(AppDbContext db)
        {
            _db = db;
            _passwordHasher = new PasswordHasher<Loginusers>();
        }

        public async Task CreateForgotRequestAsync(string username)
        {
            var normalized = username.Trim().ToLower();

            var user = await _db.Loginuser
                .Include(u => u.employee)
                .FirstOrDefaultAsync(u => u.username == normalized);

            // Unknown, admin and inactive accounts are ignored silently so this
            // endpoint cannot be used to find out which emails are registered.
            if (user == null ||
                user.role == "Admin" ||
                user.employee == null ||
                !user.employee.IsActive)
            {
                return;
            }

            var alreadyPending = await _db.PasswordRequests.AnyAsync(p =>
                p.EmployeeId == user.employeeid &&
                p.Status == PasswordRequestStatus.Pending);

            if (alreadyPending)
            {
                return;
            }

            _db.PasswordRequests.Add(new PasswordRequest
            {
                EmployeeId = user.employeeid,
                Status = PasswordRequestStatus.Pending,
                RequestedAt = DateTime.UtcNow
            });

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two requests at the same moment: the unique index already
                // holds one pending request, which is all we need.
            }
        }

        public async Task<List<PasswordRequestListDTO>> GetRequestsAsync(string? status)
        {
            var query = _db.PasswordRequests.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(p => p.Status == status);
            }

            return await query
                .OrderByDescending(p => p.RequestedAt)
                .Select(p => new PasswordRequestListDTO
                {
                    Id = p.Id,
                    EmployeeId = p.EmployeeId,
                    EmployeeCode = p.LoginUser!.employee!.EmployeeCode,
                    Name = p.LoginUser!.employee!.Name,
                    Email = p.LoginUser!.username,
                    Role = p.LoginUser!.role,
                    Status = p.Status,
                    RequestedAt = p.RequestedAt,
                    HandledAt = p.HandledAt,
                    HandledByName = _db.Employees
                        .Where(e => e.EmployeeId == p.HandledByAdminId)
                        .Select(e => e.Name)
                        .FirstOrDefault(),
                    Remarks = p.Remarks
                })
                .ToListAsync();
        }

        public async Task ApproveAsync(
            int requestId,
            int adminId,
            ApprovePasswordRequestDTO dto)
        {
            var request = await _db.PasswordRequests
                .Include(p => p.LoginUser)
                .FirstOrDefaultAsync(p => p.Id == requestId)
                ?? throw new KeyNotFoundException("Request not found.");

            if (request.Status != PasswordRequestStatus.Pending)
            {
                throw new InvalidOperationException(
                    "This request has already been handled.");
            }

            var user = request.LoginUser
                ?? throw new KeyNotFoundException("User not found.");

            user.passwordhash = _passwordHasher.HashPassword(user, dto.NewPassword);

            request.Status = PasswordRequestStatus.Approved;
            request.HandledByAdminId = adminId;
            request.HandledAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
        }

        public async Task RejectAsync(
            int requestId,
            int adminId,
            RejectPasswordRequestDTO dto)
        {
            var request = await _db.PasswordRequests
                .FirstOrDefaultAsync(p => p.Id == requestId)
                ?? throw new KeyNotFoundException("Request not found.");

            if (request.Status != PasswordRequestStatus.Pending)
            {
                throw new InvalidOperationException(
                    "This request has already been handled.");
            }

            request.Status = PasswordRequestStatus.Rejected;
            request.HandledByAdminId = adminId;
            request.HandledAt = DateTime.UtcNow;
            request.Remarks = dto.Remarks;

            await _db.SaveChangesAsync();
        }
    }
}
