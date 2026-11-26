namespace LeaveManagement.DTO
{
    /// <summary>
    /// One row in the list shown when a dashboard card is tapped
    /// (a person for user cards, a leave request for leave cards).
    /// </summary>
    public class DashboardDetailDTO
    {
        public int Id { get; set; }

        /// <summary>Main line, e.g. the person's name.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Secondary line, e.g. "EMP002 · Digital · bala@techwave.com".</summary>
        public string Subtitle { get; set; } = string.Empty;

        /// <summary>Optional extra line, e.g. the leave reason.</summary>
        public string? Detail { get; set; }

        /// <summary>Short tag shown on the right, e.g. "Manager", "Inactive", "Pending".</summary>
        public string? Badge { get; set; }
    }
}
