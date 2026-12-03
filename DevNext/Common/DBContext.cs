using Dev.CommonLibrary.Entity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Site.Entity;

namespace Site.Common;

/// <summary>アプリの DbContext。Identity のテーブルも同じ DB に持つ。</summary>
public class DBContext(DbContextOptions<DBContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, string>(options)
{
    public DbSet<UserPreviousPassword> UserPreviousPasswords { get; set; }

    public DbSet<ApprovalRequestEntity> ApprovalRequest { get; set; }

    public DbSet<NotificationEntity> Notification { get; set; }

    public DbSet<ScheduleEventEntity> ScheduleEvent { get; set; }
    public DbSet<ScheduleEventEntityHistory> ScheduleEventHistory { get; set; }
    public DbSet<ScheduleEventParticipantEntity> ScheduleEventParticipant { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        RenameIdentityTables(modelBuilder);
        UseDateTime2(modelBuilder);
    }

    /// <summary>Identity の既定のテーブル名（AspNetUsers など）を、このアプリの命名にそろえる。</summary>
    private static void RenameIdentityTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApplicationUser>().ToTable("ApplicationUser");
        modelBuilder.Entity<ApplicationRole>().ToTable("ApplicationRole");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("ApplicationUserRole");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("ApplicationUserClaim");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("ApplicationUserLogin");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("ApplicationRoleClaim");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("ApplicationUserToken");
    }

    /// <summary>SQL Server の datetime は精度と範囲が狭いので、日時の列はすべて datetime2 にする。</summary>
    private static void UseDateTime2(ModelBuilder modelBuilder)
    {
        var dateTimeProperties = modelBuilder.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(p => p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?));

        foreach (var property in dateTimeProperties)
        {
            property.SetColumnType("datetime2");
        }
    }
}
