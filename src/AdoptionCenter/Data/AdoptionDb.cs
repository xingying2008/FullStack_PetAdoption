using AdoptionCenter.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AdoptionCenter.Data;

public abstract class AdoptionDb(DbContextOptions options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<AdoptionApplication> Applications => Set<AdoptionApplication>();
    public DbSet<OrganizationEvent> Events => Set<OrganizationEvent>();
    public DbSet<UserReview> Reviews => Set<UserReview>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        // SQL databases store the timestamp but do not preserve DateTime.Kind.
        var utc = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
            time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));
        model.Entity<AppUser>().Property(u => u.CreatedDate).HasConversion(utc);
        model.Entity<AdoptionApplication>().Property(a => a.ApplicationDate).HasConversion(utc);
        model.Entity<UserReview>().Property(r => r.ReviewDate).HasConversion(utc);
        model.Entity<AppUser>().HasOne(u => u.Organization).WithMany().HasForeignKey(u => u.OrgId).OnDelete(DeleteBehavior.Restrict);
        var org = model.Entity<Organization>();
        org.HasKey(o => o.OrgId);
        org.HasIndex(o => o.OrgName).IsUnique();
        var pet = model.Entity<Pet>();
        pet.HasAlternateKey(p => new { p.PetId, p.OrgId });
        pet.HasOne(p => p.Organization).WithMany().HasForeignKey(p => p.OrgId).OnDelete(DeleteBehavior.Restrict);
        pet.HasOne(p => p.ListedBy).WithMany().HasForeignKey(p => p.ListedByUserId).OnDelete(DeleteBehavior.Restrict);
        pet.ToTable("Pets", t =>
        {
            t.HasCheckConstraint("CK_Pet_Age", "[AgeMonths] >= 0 AND [AgeMonths] <= 480");
            t.HasCheckConstraint("CK_Pet_Species", "[Species] IN (0, 1)");
        });
        var app = model.Entity<AdoptionApplication>();
        app.HasKey(a => a.ApplicationId);
        // The composite relationship also prevents assigning a pet's application to another shelter.
        app.HasOne(a => a.Pet).WithMany().HasForeignKey(a => new { a.PetId, a.OrgId })
            .HasPrincipalKey(p => new { p.PetId, p.OrgId }).OnDelete(DeleteBehavior.Restrict);
        app.HasOne(a => a.Organization).WithMany().HasForeignKey(a => a.OrgId).OnDelete(DeleteBehavior.Restrict);
        app.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        app.HasOne(a => a.ReviewedBy).WithMany().HasForeignKey(a => a.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
        app.HasIndex(a => new { a.PetId, a.UserId }).IsUnique().HasFilter("[ApplicationStatus] = 0");
        app.HasIndex(a => a.PetId).IsUnique().HasFilter("[ApplicationStatus] = 1");
        var evt = model.Entity<OrganizationEvent>();
        evt.HasKey(e => e.EventId);
        evt.HasOne(e => e.Organization).WithMany().HasForeignKey(e => e.OrgId).OnDelete(DeleteBehavior.Restrict);
        evt.ToTable("Events", t => t.HasCheckConstraint("CK_Event_Time", "[EndDateTime] > [StartDateTime]"));
        var review = model.Entity<UserReview>();
        review.HasKey(r => r.ReviewId);
        review.HasIndex(r => new { r.UserId, r.OrgId }).IsUnique();
        review.HasOne(r => r.Organization).WithMany().HasForeignKey(r => r.OrgId).OnDelete(DeleteBehavior.Restrict);
        review.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
        review.ToTable("Reviews", t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] BETWEEN 1 AND 5"));
    }

    public override Task<int> SaveChangesAsync(CancellationToken token = default)
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State == EntityState.Modified
                     && e.Metadata.FindProperty("Version") != null))
            entry.Property("Version").CurrentValue = Guid.NewGuid();
        return base.SaveChangesAsync(token);
    }
}

public class SqliteAdoptionDb(DbContextOptions<SqliteAdoptionDb> options) : AdoptionDb(options);
public class SqlServerAdoptionDb(DbContextOptions<SqlServerAdoptionDb> options) : AdoptionDb(options);

// Separate model snapshots keep the migrations native to each database engine.
public class SqliteDesignFactory : IDesignTimeDbContextFactory<SqliteAdoptionDb>
{
    public SqliteAdoptionDb CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<SqliteAdoptionDb>().UseSqlite("Data Source=design.db").Options);
}
public class SqlServerDesignFactory : IDesignTimeDbContextFactory<SqlServerAdoptionDb>
{
    public SqlServerAdoptionDb CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<SqlServerAdoptionDb>().UseSqlServer(
            @"Server=.\SQLEXPRESS;Database=CheungCheungAdoption;Trusted_Connection=True;TrustServerCertificate=True").Options);
}
