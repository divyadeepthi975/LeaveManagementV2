using LeaveManagement.Data;
using LeaveManagement.DTO;
using LeaveManagement.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Services
{
    public class DashboardService
    {
        private readonly AppDbContext _db;

        public DashboardService(AppDbContext db)
        {
            _db = db;
        }

        // Card keys the app sends to GET api/dashboard/details/{card}.
        public static class Cards
        {
            // Admin
            public const string Managers = "managers";
            public const string Employees = "employees";
            public const string ActiveUsers = "active-users";
            public const string InactiveUsers = "inactive-users";
            public const string OnLeaveToday = "on-leave-today";
            // Admin + manager
            public const string Pending = "pending";
            // Manager
            public const string Team = "team";
            public const string ActiveTeam = "active-team";
            public const string Approved = "approved";
            public const string Rejected = "rejected";
            public const string LeaveDays = "leave-days";
        }

        // ------------------------------------------------------------------
        // Shared queries: the card counts and the tap-through lists both use
        // these, so a list always contains exactly what its card counts.
        // ------------------------------------------------------------------

        /// <summary>Employees visible to the caller (a manager sees only direct reports).</summary>
        private IQueryable<Employee> EmployeeScope(int? managerId) =>
            managerId.HasValue
                ? _db.Employees.Where(e => e.ManagerId == managerId.Value)
                : _db.Employees;

        /// <summary>Leave requests visible to the caller (a manager sees only their team's).</summary>
        private IQueryable<Leaverequest> LeaveScope(int? managerId) =>
            managerId.HasValue
                ? _db.Leaverequests.Where(l => _db.Employees.Any(e =>
                    e.EmployeeId == l.employeeid && e.ManagerId == managerId.Value))
                : _db.Leaverequests;

        /// <summary>Approved/rejected requests; a manager only sees the ones they decided.</summary>
        private IQueryable<Leaverequest> DecidedScope(string status, int? managerId, string? managerUsername) =>
            // approvedby now holds the manager's name (older rows may still hold their username).
            LeaveScope(managerId).Where(l =>
                l.status == status &&
                (!managerId.HasValue ||
                 l.approvedby == managerUsername ||
                 l.approvedby == _db.Employees.Where(e => e.EmployeeId == managerId.Value).Select(e => e.Name).FirstOrDefault()));

        /// <summary>All non-admin users (admin views only).</summary>
        private IQueryable<Employee> NonAdminUsers() =>
            _db.Employees.Where(e => e.loginuser != null && e.loginuser.role != "Admin");

        private IQueryable<Employee> UsersWithRole(string role) =>
            _db.Employees.Where(e => e.loginuser != null && e.loginuser.role == role);

        /// <summary>Approved leave covering today (a manager sees only their team).</summary>
        private IQueryable<Leaverequest> OnLeaveTodayScope(int? managerId = null)
        {
            var today = DateTime.Today;
            return LeaveScope(managerId).Where(l =>
                l.status == "Approved" && l.fromdate.Date <= today && l.todate.Date >= today);
        }

        // ------------------------------------------------------------------
        // Summary (card numbers)
        // ------------------------------------------------------------------

        public async Task<DashboardDTO> GetDashboardSummary(int? managerId = null, string? managerUsername = null)
        {
            var employeeQuery = EmployeeScope(managerId);
            var leaveQuery = LeaveScope(managerId);

            int totalEmployees = await employeeQuery.CountAsync();
            int activeEmployees = managerId.HasValue
                ? await employeeQuery.CountAsync(e => e.IsActive)
                : await employeeQuery.CountAsync();

            int pendingRequests = await leaveQuery.CountAsync(l => l.status == "Pending");
            int approvedRequests = await DecidedScope("Approved", managerId, managerUsername).CountAsync();
            int rejectedRequests = await DecidedScope("Rejected", managerId, managerUsername).CountAsync();

            var approvedLeaves = await DecidedScope("Approved", managerId, managerUsername)
                .Select(l => new { l.fromdate, l.todate })
                .ToListAsync();
            var totalApprovedDays = approvedLeaves.Sum(l => (l.todate - l.fromdate).Days + 1);

            var summary = new DashboardDTO
            {
                TotalEmployees = totalEmployees,
                ActiveEmployees = activeEmployees,
                PendingRequests = pendingRequests,
                ApprovedRequests = approvedRequests,
                RejectedRequests = rejectedRequests,
                TotalLeavesTaken = totalApprovedDays,
                OnLeaveToday = await OnLeaveTodayScope(managerId).Select(l => l.employeeid).Distinct().CountAsync()
            };

            if (!managerId.HasValue)
            {
                summary.TotalManagers = await UsersWithRole("Manager").CountAsync();
                summary.TotalStaff = await UsersWithRole("Employee").CountAsync();
                // Includes the admin, so the number matches the Users tab filtered to "Active".
                summary.ActiveUsers = await _db.Employees.CountAsync(e => e.loginuser != null && e.IsActive);
                summary.InactiveUsers = await NonAdminUsers().CountAsync(e => !e.IsActive);
            }

            return summary;
        }

        // ------------------------------------------------------------------
        // Details (rows shown when a card is tapped)
        // ------------------------------------------------------------------

        /// <summary>
        /// Rows behind a dashboard card. Returns null when the card key is unknown
        /// or not available to the caller's role.
        /// </summary>
        public async Task<List<DashboardDetailDTO>?> GetDetails(string card, int? managerId, string? managerUsername)
        {
            var isAdmin = !managerId.HasValue;

            return card.ToLowerInvariant() switch
            {
                // Admin
                Cards.Managers when isAdmin => await UserRows(UsersWithRole("Manager"), showStatus: true),
                Cards.Employees when isAdmin => await UserRows(UsersWithRole("Employee"), showStatus: true),
                Cards.ActiveUsers when isAdmin => await UserRows(NonAdminUsers().Where(e => e.IsActive), showStatus: false),
                Cards.InactiveUsers when isAdmin => await UserRows(NonAdminUsers().Where(e => !e.IsActive), showStatus: false),
                // Both (a manager sees only their team)
                Cards.OnLeaveToday => await LeaveRows(OnLeaveTodayScope(managerId)),
                Cards.Pending => await LeaveRows(LeaveScope(managerId).Where(l => l.status == "Pending")),

                // Manager
                Cards.Team when !isAdmin => await UserRows(EmployeeScope(managerId), showStatus: true),
                Cards.ActiveTeam when !isAdmin => await UserRows(EmployeeScope(managerId).Where(e => e.IsActive), showStatus: false),
                Cards.Approved when !isAdmin => await LeaveRows(DecidedScope("Approved", managerId, managerUsername)),
                Cards.Rejected when !isAdmin => await LeaveRows(DecidedScope("Rejected", managerId, managerUsername)),
                Cards.LeaveDays when !isAdmin => await LeaveRows(DecidedScope("Approved", managerId, managerUsername)),

                _ => null
            };
        }

        private static async Task<List<DashboardDetailDTO>> UserRows(IQueryable<Employee> query, bool showStatus)
        {
            var users = await query
                .OrderBy(e => e.Name)
                .Select(e => new
                {
                    e.EmployeeId,
                    e.Name,
                    e.EmployeeCode,
                    e.Department,
                    e.Email,
                    e.IsActive,
                    e.JoiningDate,
                    Role = e.loginuser != null ? e.loginuser.role : string.Empty,
                    ManagerName = e.Manager != null ? e.Manager.Name : null
                })
                .ToListAsync();

            return users.Select(u => new DashboardDetailDTO
            {
                Id = u.EmployeeId,
                Title = u.Name,
                Subtitle = $"{u.EmployeeCode} · {u.Department} · {u.Email}",
                Detail = string.IsNullOrWhiteSpace(u.ManagerName) ? u.Role : $"{u.Role} · Reports to {u.ManagerName}",
                Badge = showStatus ? (u.IsActive ? "Active" : "Inactive") : u.Role,
                Kind = "User",
                Category = u.Department,
                Role = u.Role,
                Status = u.IsActive ? "Active" : "Inactive",
                FromDate = u.JoiningDate
            }).ToList();
        }

        private static async Task<List<DashboardDetailDTO>> LeaveRows(IQueryable<Leaverequest> query)
        {
            var leaves = await query
                .OrderByDescending(l => l.fromdate)
                .Select(l => new
                {
                    l.leaverequestid,
                    Name = l.Employee != null ? l.Employee.Name : "Unknown",
                    LeaveType = l.Leavetype != null ? l.Leavetype.leavetypename : "Leave",
                    l.fromdate,
                    l.todate,
                    l.reason,
                    l.status,
                    l.approvedby
                })
                .ToListAsync();

            return leaves.Select(l =>
            {
                var days = (l.todate.Date - l.fromdate.Date).Days + 1;
                var decidedBy = string.IsNullOrWhiteSpace(l.approvedby) ? string.Empty : $" · by {l.approvedby}";
                return new DashboardDetailDTO

                {
                    Id = l.leaverequestid,
                    Title = l.Name,
                    Subtitle = $"{l.LeaveType} · {l.fromdate:dd MMM} – {l.todate:dd MMM yyyy} ({days} day{(days == 1 ? "" : "s")})",
                    Detail = $"{l.reason}{decidedBy}",
                    Badge = l.status,
                    Kind = "Leave",
                    Category = l.LeaveType,
                    Status = l.status,
                    FromDate = l.fromdate,
                    ToDate = l.todate
                };
            }).ToList();
        }
    }
}
