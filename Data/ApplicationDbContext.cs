using hh_analysis.Models;
using hh_analysis.Models.Scaffold;
using Microsoft.EntityFrameworkCore;

namespace hh_analysis.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<JobOffer> JobOffers => Set<JobOffer>();
    public DbSet<Description> Descriptions => Set<Description>();
    public DbSet<ApiDatum> ApiData => Set<ApiDatum>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<CrawlerState> CrawlerStates => Set<CrawlerState>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<JobOffer>(entity =>
        {
            entity.ToTable("job_offers");
            entity.HasKey(e => e.JobOfferId);
            entity.HasIndex(e => e.HhId).IsUnique();
            entity.Property(e => e.Title).IsRequired().HasMaxLength(500);
            entity.Property(e => e.Url).HasMaxLength(500);
            entity.Property(e => e.PublishedAt);
            entity.Property(e => e.ParsedAt);

            entity.HasOne(d => d.Description)
                .WithMany(p => p.JobOffers)
                .HasForeignKey(d => d.DescriptionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Description>(entity =>
        {
            entity.ToTable("descriptions");
            entity.HasKey(e => e.DescriptionId);
            entity.Property(e => e.Content).HasColumnType("text");
            entity.Property(e => e.CleanContent).HasColumnType("text");
        });

        modelBuilder.Entity<ApiDatum>(entity =>
        {
            entity.ToTable("api_data");
            entity.HasKey(e => e.DataId);
            entity.Property(e => e.EmployerName).HasMaxLength(200);
            entity.Property(e => e.EmployerId).HasMaxLength(50);
            entity.Property(e => e.AreaName).HasMaxLength(200);
            entity.Property(e => e.SalaryCurrency).HasMaxLength(10);
            entity.Property(e => e.Experience).HasMaxLength(100);
            entity.Property(e => e.Employment).HasMaxLength(100);
            entity.Property(e => e.Schedule).HasMaxLength(100);

            entity.HasOne(d => d.JobOffer)
                .WithMany(p => p.ApiData)
                .HasForeignKey(d => d.JobOfferId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Skill>(entity =>
        {
            entity.ToTable("skills");
            entity.HasKey(e => e.SkillRecordId);
            entity.Property(e => e.KeySkills).HasColumnType("text");

            entity.HasOne(d => d.JobOffer)
                .WithMany(p => p.Skills)
                .HasForeignKey(d => d.JobOfferId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CrawlerState>(entity =>
        {
            entity.ToTable("crawler_state");
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(e => e.UserId);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Email).IsRequired().HasMaxLength(320);
            entity.Property(e => e.PasswordHash).IsRequired();
            entity.Property(e => e.CreatedAt);
            entity.Ignore(e => e.Queries);
        });
    }
}

