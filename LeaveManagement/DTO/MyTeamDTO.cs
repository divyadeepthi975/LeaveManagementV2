namespace LeaveManagement.DTO
{
    /// <summary>An employee's team: their (active) manager and the other active employees under that manager.</summary>
    public class MyTeamDTO
    {
        public EmployeewithIDDTO? Manager { get; set; }
        public List<EmployeewithIDDTO> Members { get; set; } = new();
    }
}
