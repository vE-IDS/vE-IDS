using Microsoft.EntityFrameworkCore;

namespace VeIds.Api.Data;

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

    public static Task EnsureSchemaAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        if (!db.Database.IsRelational())
            return db.Database.EnsureCreatedAsync(cancellationToken);

        const string sql = """
            CREATE TABLE IF NOT EXISTS "users" (
                "id" serial PRIMARY KEY NOT NULL,
                "cid" text NOT NULL,
                "first_name" text NOT NULL,
                "last_name" text NOT NULL,
                "email" text NOT NULL,
                "rating" integer NOT NULL,
                CONSTRAINT "users_cid_unique" UNIQUE("cid")
            );
            CREATE TABLE IF NOT EXISTS "sessions" (
                "hash" text PRIMARY KEY NOT NULL,
                "user_id" integer NOT NULL,
                "expires" timestamp with time zone NOT NULL,
                CONSTRAINT "sessions_user_id_users_id_fk"
                    FOREIGN KEY ("user_id") REFERENCES "public"."users"("id")
                    ON DELETE cascade ON UPDATE no action
            );
            """;

        return db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }
}
