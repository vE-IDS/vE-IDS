using Microsoft.EntityFrameworkCore;

namespace vEIDS.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(u => u.Cid).HasColumnName("cid").IsRequired();
            entity.HasIndex(u => u.Cid).IsUnique().HasDatabaseName("users_cid_unique");
            entity.Property(u => u.FirstName).HasColumnName("first_name").IsRequired();
            entity.Property(u => u.LastName).HasColumnName("last_name").IsRequired();
            entity.Property(u => u.Email).HasColumnName("email").IsRequired();
            entity.Property(u => u.Rating).HasColumnName("rating").IsRequired();
            entity.Property(u => u.createdAt).HasColumnName("createdAt").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
            entity.Property(u => u.updatedAt).HasColumnName("updatedAt").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        });

        modelBuilder.Entity<Session>(entity =>
        {
            entity.ToTable("sessions");
            entity.HasKey(s => s.Hash);
            entity.Property(s => s.Hash).HasColumnName("hash");
            entity.Property(s => s.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(s => s.Expires).HasColumnName("expires").IsRequired();
            entity.HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .HasConstraintName("sessions_user_id_users_id_fk")
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
