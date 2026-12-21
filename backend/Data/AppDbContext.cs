using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Data;

/// <summary>
/// Maps the leave model to PostgreSQL and tracks related changes for a single scope. Request and balance
/// services must share this context so that one save participates in one transaction.
/// </summary>
/// <param name="options">The provider and seeding configuration supplied by the host.</param>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>The accounts used for authentication, ownership and decision references.</summary>
    public DbSet<User> Users => Set<User>();
    /// <summary>The reference data shared by requests and allocations.</summary>
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    /// <summary>The shared calendar used for new requests, never to reconstruct historical charges.</summary>
    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();
    /// <summary>The history from which active consumption is derived.</summary>
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    /// <summary>The stored entitlements checked against request history.</summary>
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();

    /// <summary>
    /// Configures row-level integrity. Cross-row overlap, role checks and reconciliation still require the
    /// service layer.
    /// </summary>
    /// <param name="modelBuilder">The model used for database access and migration comparisons.</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var holidays = modelBuilder.Entity<PublicHoliday>();
        holidays.ToTable("public_holidays", table =>
            table.HasCheckConstraint("ck_public_holidays_name", "name ~ '[^[:space:]]'"));
        holidays.HasKey(row => row.HolidayDate);
        holidays.Property(row => row.HolidayDate).HasColumnName("holiday_date").ValueGeneratedNever();
        holidays.Property(row => row.Name).HasColumnName("name").HasMaxLength(200);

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

        // Numeric (5, 1) stores one fractional digit. The checks restrict that digit to half-day steps and keep
        // the remainder within the allocation. The key prevents duplicate entitlements, not concurrent spending.
        var balances = modelBuilder.Entity<LeaveBalance>();
        balances.ToTable("leave_balances", table =>
        {
            table.HasCheckConstraint("ck_balances_year", "calendar_year BETWEEN 1 AND 9999");
            table.HasCheckConstraint("ck_balances_days", """
                allocated_days <> 'NaN'::numeric AND remaining_days BETWEEN 0 AND allocated_days
                AND mod(allocated_days, 0.5) = 0 AND mod(remaining_days, 0.5) = 0
                """);
        });
        balances.HasKey(row => new { row.EmployeeId, row.LeaveTypeCode, row.CalendarYear });
        balances.Property(row => row.EmployeeId).HasColumnName("employee_id");
        balances.Property(row => row.LeaveTypeCode).HasColumnName("leave_type_code").HasMaxLength(16);
        balances.Property(row => row.CalendarYear).HasColumnName("calendar_year");
        balances.Property(row => row.AllocatedDays).HasColumnName("allocated_days").HasPrecision(5, 1);
        balances.Property(row => row.RemainingDays).HasColumnName("remaining_days").HasPrecision(5, 1);
        balances.HasOne<User>().WithMany().HasForeignKey(row => row.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        balances.HasOne<LeaveType>().WithMany().HasForeignKey(row => row.LeaveTypeCode).OnDelete(DeleteBehavior.Restrict);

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
            // Cancellation is an employee action. Requiring both manager fields together prevents partial decisions
            // and keeps them off cancelled rows.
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

        // Restrict deletion so that removing a referenced account or type cannot erase or detach history.
        requests.HasOne<User>().WithMany().HasForeignKey(request => request.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
        requests.HasOne<User>().WithMany().HasForeignKey(request => request.DecidedById)
            .OnDelete(DeleteBehavior.Restrict);
        requests.HasOne<LeaveType>().WithMany().HasForeignKey(request => request.LeaveTypeCode)
            .OnDelete(DeleteBehavior.Restrict);

        // The index helps find conflicting ranges but does not enforce exclusivity. Writers must lock the owner.
        requests.HasIndex(request => new { request.EmployeeId, request.Status, request.StartDate, request.EndDate })
            .HasDatabaseName("ix_requests_overlap");
        requests.HasIndex(request => new { request.EmployeeId, request.CreatedAt })
            .HasDatabaseName("ix_requests_employee_history");
        requests.HasIndex(request => new { request.Status, request.CreatedAt })
            .HasDatabaseName("ix_requests_status_created");
    }
}
