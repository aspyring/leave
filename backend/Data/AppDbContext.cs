using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<User>();
        users.ToTable("users", table =>
        {
            table.HasCheckConstraint("ck_users_role", "role IN ('Employee', 'Manager')");
            table.HasCheckConstraint("ck_users_email",
                "email <> '' AND email = lower(email) AND email !~ '^[[:space:]]|[[:space:]]$'");
        });
        users.Property(user => user.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        users.Property(user => user.Email).HasColumnName("email").HasMaxLength(254);
        users.Property(user => user.DisplayName).HasColumnName("display_name").HasMaxLength(120);
        users.Property(user => user.PasswordHash).HasColumnName("password_hash");
        users.Property(user => user.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(16);
        users.HasIndex(user => user.Email).IsUnique();

        var types = modelBuilder.Entity<LeaveType>();
        types.ToTable("leave_types");
        types.HasKey(type => type.Code);
        types.Property(type => type.Code).HasColumnName("code").HasMaxLength(16);
        types.Property(type => type.DisplayName).HasColumnName("display_name").HasMaxLength(120);

        var requests = modelBuilder.Entity<LeaveRequest>();
        requests.ToTable("leave_requests", table =>
        {
            table.HasCheckConstraint("ck_requests_dates",
                "start_date <= end_date AND extract(year from start_date) = extract(year from end_date)");
            table.HasCheckConstraint("ck_requests_duration", """
                days_taken > 0 AND days_taken <> 'NaN'::numeric AND (
                    (day_part = 'FullDay' AND days_taken = trunc(days_taken))
                    OR (day_part IN ('Morning', 'Afternoon') AND start_date = end_date AND days_taken = 0.5)
                )
                """);
            table.HasCheckConstraint("ck_requests_decision", """
                (status IN ('Pending', 'Cancelled') AND decided_by_id IS NULL AND decided_at IS NULL)
                OR (status IN ('Approved', 'Rejected') AND decided_by_id IS NOT NULL AND decided_at IS NOT NULL)
                """);
            table.HasCheckConstraint("ck_requests_rejection_reason", """
                (status = 'Rejected' AND rejection_reason IS NOT NULL AND rejection_reason ~ '[^[:space:]]')
                OR (status <> 'Rejected' AND rejection_reason IS NULL)
                """);
            table.HasCheckConstraint("ck_requests_version", "version > 0");
        });
        requests.Property(request => request.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        requests.Property(request => request.EmployeeId).HasColumnName("employee_id");
        requests.Property(request => request.LeaveTypeCode).HasColumnName("leave_type_code").HasMaxLength(16);
        requests.Property(request => request.StartDate).HasColumnName("start_date");
        requests.Property(request => request.EndDate).HasColumnName("end_date");
        requests.Property(request => request.DayPart).HasColumnName("day_part").HasConversion<string>().HasMaxLength(16);
        requests.Property(request => request.DaysTaken).HasColumnName("days_taken").HasPrecision(5, 1);
        requests.Property(request => request.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        requests.Property(request => request.DecidedById).HasColumnName("decided_by_id");
        requests.Property(request => request.DecidedAt).HasColumnName("decided_at");
        requests.Property(request => request.RejectionReason).HasColumnName("rejection_reason");
        requests.Property(request => request.CreatedAt).HasColumnName("created_at");
        requests.Property(request => request.UpdatedAt).HasColumnName("updated_at");
        requests.Property(request => request.Version).HasColumnName("version").IsConcurrencyToken().HasDefaultValue(1);

        requests.HasOne<User>().WithMany().HasForeignKey(request => request.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
        requests.HasOne<User>().WithMany().HasForeignKey(request => request.DecidedById)
            .OnDelete(DeleteBehavior.Restrict);
        requests.HasOne<LeaveType>().WithMany().HasForeignKey(request => request.LeaveTypeCode)
            .OnDelete(DeleteBehavior.Restrict);

        requests.HasIndex(request => new { request.EmployeeId, request.Status, request.StartDate, request.EndDate })
            .HasDatabaseName("ix_requests_overlap");
        requests.HasIndex(request => new { request.EmployeeId, request.CreatedAt })
            .HasDatabaseName("ix_requests_employee_history");
        requests.HasIndex(request => new { request.Status, request.CreatedAt })
            .HasDatabaseName("ix_requests_status_created");
    }
}
