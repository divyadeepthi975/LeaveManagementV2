namespace LeaveManagement.DTO
{
    public class DashboardDTO
    {
        public int TotalEmployees { get; set; }

        public int ActiveEmployees { get; set; }

        public int PendingRequests { get; set; }

        public int ApprovedRequests { get; set; }

        public int RejectedRequests { get; set; }

        public int TotalLeavesTaken { get; set; }

        // ----- Admin-only (zero for managers) -----

        /// <summary>Users with the Manager role.</summary>
        public int TotalManagers { get; set; }

        /// <summary>Users with the Employee role.</summary>
        public int TotalStaff { get; set; }

        /// <summary>Active managers + employees (admin excluded).</summary>
        public int ActiveUsers { get; set; }

        /// <summary>Deactivated managers + employees (admin excluded).</summary>
        public int InactiveUsers { get; set; }

        /// <summary>People on approved leave today.</summary>
        public int OnLeaveToday { get; set; }
    }
}