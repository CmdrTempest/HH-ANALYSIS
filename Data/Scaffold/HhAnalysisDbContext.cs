using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using hh_analysis.Models.Scaffold;

namespace hh_analysis.Data.Scaffold;

public partial class HhAnalysisDbContext : DbContext
{
    public HhAnalysisDbContext(DbContextOptions<HhAnalysisDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<ApiDatum> ApiData { get; set; }

    public virtual DbSet<Description> Descriptions { get; set; }

    public virtual DbSet<JobOffer> JobOffers { get; set; }

    public virtual DbSet<Query> Queries { get; set; }

    public virtual DbSet<Skill> Skills { get; set; }

    public virtual DbSet<User> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("uuid-ossp");

        modelBuilder.Entity<ApiDatum>(entity =>
        {
            entity.HasKey(e => e.DataId).HasName("api_data_pkey");

            entity.ToTable("api_data");

            entity.Property(e => e.DataId)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("data_id");
            entity.Property(e => e.AreaName).HasColumnName("area_name");
            entity.Property(e => e.EmployerId)
                .HasMaxLength(50)
                .HasColumnName("employer_id");
            entity.Property(e => e.EmployerName).HasColumnName("employer_name");
            entity.Property(e => e.Employment).HasColumnName("employment");
            entity.Property(e => e.Experience).HasColumnName("experience");
            entity.Property(e => e.JobOfferId).HasColumnName("job_offer_id");
            entity.Property(e => e.SalaryCurrency)
                .HasMaxLength(10)
                .HasColumnName("salary_currency");
            entity.Property(e => e.SalaryFrom).HasColumnName("salary_from");
            entity.Property(e => e.SalaryTo).HasColumnName("salary_to");
            entity.Property(e => e.Schedule).HasColumnName("schedule");

            entity.HasOne(d => d.JobOffer).WithMany(p => p.ApiData)
                .HasForeignKey(d => d.JobOfferId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("api_data_job_offer_id_fkey");
        });

        modelBuilder.Entity<Description>(entity =>
        {
            entity.HasKey(e => e.DescriptionId).HasName("descriptions_pkey");

            entity.ToTable("descriptions");

            entity.Property(e => e.DescriptionId)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("description_id");
            entity.Property(e => e.CleanContent).HasColumnName("clean_content");
            entity.Property(e => e.Content).HasColumnName("content");
        });

        modelBuilder.Entity<JobOffer>(entity =>
        {
            entity.HasKey(e => e.JobOfferId).HasName("job_offers_pkey");

            entity.ToTable("job_offers");

            entity.HasIndex(e => e.ClusterGroup, "idx_job_offers_cluster");

            entity.HasIndex(e => e.PublishedAt, "idx_job_offers_published");

            entity.HasIndex(e => e.HhId, "job_offers_hh_id_key").IsUnique();

            entity.Property(e => e.JobOfferId)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("job_offer_id");
            entity.Property(e => e.ClusterGroup).HasColumnName("cluster_group");
            entity.Property(e => e.DescriptionId).HasColumnName("description_id");
            entity.Property(e => e.HhId)
                .HasMaxLength(50)
                .HasColumnName("hh_id");
            entity.Property(e => e.ParsedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("parsed_at");
            entity.Property(e => e.PublishedAt).HasColumnName("published_at");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Url).HasColumnName("url");

            entity.HasOne(d => d.Description).WithMany(p => p.JobOffers)
                .HasForeignKey(d => d.DescriptionId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("job_offers_description_id_fkey");
        });

        modelBuilder.Entity<Query>(entity =>
        {
            entity.HasKey(e => e.QueryId).HasName("queries_pkey");

            entity.ToTable("queries");

            entity.Property(e => e.QueryId)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("query_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.QueryText).HasColumnName("query_text");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.Queries)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("queries_user_id_fkey");
        });

        modelBuilder.Entity<Skill>(entity =>
        {
            entity.HasKey(e => e.SkillRecordId).HasName("skills_pkey");

            entity.ToTable("skills");

            entity.HasIndex(e => e.KeySkills, "idx_skills_gin").HasMethod("gin");

            entity.Property(e => e.SkillRecordId)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("skill_record_id");
            entity.Property(e => e.JobOfferId).HasColumnName("job_offer_id");
            entity.Property(e => e.KeySkills)
                .HasColumnType("jsonb")
                .HasColumnName("key_skills");

            entity.HasOne(d => d.JobOffer).WithMany(p => p.Skills)
                .HasForeignKey(d => d.JobOfferId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("skills_job_offer_id_fkey");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "users_email_key").IsUnique();

            entity.Property(e => e.UserId)
                .HasDefaultValueSql("uuid_generate_v4()")
                .HasColumnName("user_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
