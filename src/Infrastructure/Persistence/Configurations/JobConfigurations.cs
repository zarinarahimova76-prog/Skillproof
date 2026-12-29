using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SkillProof.Domain.Entities;

namespace SkillProof.Infrastructure.Persistence.Configurations;

internal sealed class VacancyConfiguration : IEntityTypeConfiguration<Vacancy>
{
    public void Configure(EntityTypeBuilder<Vacancy> b)
    {
        b.ToTable("vacancies");
        b.Property(v => v.Title).HasMaxLength(200).IsRequired();
        b.Property(v => v.Description).HasMaxLength(10000).IsRequired();
        b.Property(v => v.Requirements).HasMaxLength(10000);
        b.Property(v => v.Location).HasMaxLength(200);
        b.Property(v => v.SalaryCurrency).HasMaxLength(3);
        b.Property(v => v.SourceUrl).HasMaxLength(500);
        b.Property(v => v.SourceName).HasMaxLength(100);
        b.Property(v => v.EmployerName).HasMaxLength(200);
        b.HasIndex(v => new { v.Status, v.PublishedAt });
        b.HasIndex(v => v.CompanyId);
        b.HasIndex(v => v.ProfessionId);
        b.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.CreatedBy).WithMany().HasForeignKey(v => v.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.Profession).WithMany().HasForeignKey(v => v.ProfessionId).OnDelete(DeleteBehavior.SetNull);
        b.ToTable(t => t.HasCheckConstraint("ck_vacancy_salary_range",
            "\"SalaryMin\" IS NULL OR \"SalaryMax\" IS NULL OR \"SalaryMin\" <= \"SalaryMax\""));
    }
}

internal sealed class VacancySkillConfiguration : IEntityTypeConfiguration<VacancySkill>
{
    public void Configure(EntityTypeBuilder<VacancySkill> b)
    {
        b.ToTable("vacancy_skills");
        b.HasKey(x => new { x.VacancyId, x.SkillId });
        b.HasIndex(x => x.SkillId);
        b.HasOne(x => x.Vacancy).WithMany(v => v.Skills).HasForeignKey(x => x.VacancyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Skill).WithMany().HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> b)
    {
        b.ToTable("job_applications");
        b.Property(a => a.CoverLetter).HasMaxLength(4000);
        b.Property(a => a.EmployerNote).HasMaxLength(2000);
        // Запрет повторных откликов на уровне БД.
        b.HasIndex(a => new { a.VacancyId, a.CandidateProfileId }).IsUnique();
        b.HasIndex(a => new { a.CandidateProfileId, a.Status });
        b.HasIndex(a => new { a.VacancyId, a.Status });
        b.HasOne(a => a.Vacancy).WithMany(v => v.Applications).HasForeignKey(a => a.VacancyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(a => a.CandidateProfile).WithMany().HasForeignKey(a => a.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class FavoriteCandidateConfiguration : IEntityTypeConfiguration<FavoriteCandidate>
{
    public void Configure(EntityTypeBuilder<FavoriteCandidate> b)
    {
        b.ToTable("favorite_candidates");
        b.Property(f => f.Note).HasMaxLength(1000);
        b.HasIndex(f => new { f.EmployerUserId, f.CandidateProfileId }).IsUnique();
        b.HasOne(f => f.EmployerUser).WithMany().HasForeignKey(f => f.EmployerUserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(f => f.CandidateProfile).WithMany().HasForeignKey(f => f.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications");
        b.Property(n => n.Title).HasMaxLength(200).IsRequired();
        b.Property(n => n.Message).HasMaxLength(1000).IsRequired();
        b.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });
        b.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.Property(l => l.Action).HasMaxLength(100).IsRequired();
        b.Property(l => l.EntityType).HasMaxLength(100).IsRequired();
        b.Property(l => l.EntityId).HasMaxLength(64);
        b.Property(l => l.Details).HasMaxLength(2000);
        b.Property(l => l.IpAddress).HasMaxLength(64);
        b.HasIndex(l => l.CreatedAt);
        b.HasIndex(l => new { l.UserId, l.CreatedAt });
        b.HasIndex(l => new { l.EntityType, l.EntityId });
    }
}
