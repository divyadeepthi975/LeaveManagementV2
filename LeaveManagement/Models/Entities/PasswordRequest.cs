using System.ComponentModel.DataAnnotations;

namespace LeaveManagement.Models.Entities
{
    public static class PasswordRequestStatus
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
    }

    // A forgot-password request raised by an employee or manager.
    // The admin handles it by setting a new password for the user.
    public class PasswordRequest
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Required]
        [StringLength(10)]
        public string Status { get; set; } = PasswordRequestStatus.Pending;

        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

        public int? HandledByAdminId { get; set; }

        public DateTime? HandledAt { get; set; }

        [StringLength(250)]
        public string? Remarks { get; set; }

        public Loginusers? LoginUser { get; set; }
    }
}
