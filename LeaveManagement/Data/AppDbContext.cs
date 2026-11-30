using LeaveManagement.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<Employee> Employees { get; set; }

        public DbSet<Leavetype> Leavetypes { get; set; }

        public DbSet<Leaverequest> Leaverequests { get; set; }

        public DbSet<Leavebalance> Leavebalances { get; set; }
        public DbSet<Loginusers> Loginuser { get; set; }

        public DbSet<PasswordRequest> PasswordRequests { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.EmployeeCode)
                .IsUnique();

            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.Email)
                .IsUnique();

            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.ManagerId);

            modelBuilder.Entity<Employee>()
                .HasOne(e => e.Manager)
                .WithMany(e => e.DirectReports)
                .HasForeignKey(e => e.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Leaverequest>()
                .HasOne(l => l.Employee)
                .WithMany()
                .HasForeignKey(l => l.employeeid)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Leaverequest>()
                .HasOne(l => l.Leavetype)
                .WithMany()
                .HasForeignKey(l => l.leavetypeid)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Leavetype>()
                .HasIndex(l => l.leavetypename)
                .IsUnique();

            modelBuilder.Entity<Leavebalance>()
                .HasOne(l => l.Employee)
                .WithMany()
                .HasForeignKey(l => l.employeeid)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Leavebalance>()
                .HasOne(l => l.Leavetype)
                .WithMany()
                .HasForeignKey(l => l.leavetypeid)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Leavebalance>()
                .HasIndex(l => new
                {
                    l.employeeid,
                    l.leavetypeid
                })
                .IsUnique();

            modelBuilder.Entity<Loginusers>()
            .HasKey(l => l.employeeid);

            modelBuilder.Entity<Loginusers>()
                .HasOne(l => l.employee)
                .WithOne(e => e.loginuser)
                .HasForeignKey<Employee>(e => e.EmployeeId)
                .HasPrincipalKey<Loginusers>(l => l.employeeid)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Loginusers>()
            .HasIndex(l => l.username)
            .IsUnique();

            modelBuilder.Entity<Loginusers>()
                .HasIndex(l => l.role)
                .HasFilter("[role] = 'Admin'")
                .IsUnique();

            modelBuilder.Entity<PasswordRequest>()
                .HasOne(p => p.LoginUser)
                .WithMany()
                .HasForeignKey(p => p.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // At most one pending forgot-password request per user
            modelBuilder.Entity<PasswordRequest>()
                .HasIndex(p => p.EmployeeId)
                .HasFilter("[Status] = 'Pending'")
                .IsUnique();
        }
    }
}
