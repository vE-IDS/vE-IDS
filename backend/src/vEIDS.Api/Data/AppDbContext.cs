using Microsoft.EntityFrameworkCore;

namespace vEIDS.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<PanelLayout> PanelLayouts => Set<PanelLayout>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<User>();
        users.HasIndex(u => u.Cid).IsUnique().HasDatabaseName("users_cid_unique");
        users.Property(u => u.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        users.Property(u => u.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

        modelBuilder.Entity<Session>().HasOne(s => s.User).WithMany()
            .HasForeignKey(s => s.UserId).HasConstraintName("sessions_user_id_users_id_fk");
    }
}
