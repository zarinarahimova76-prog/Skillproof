using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SkillProof.Domain.Entities;

namespace SkillProof.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(u => u.FirstName).HasMaxLength(100).IsRequired();
        b.Property(u => u.LastName).HasMaxLength(100).IsRequired();
        b.Property(u => u.CreatedAt).IsRequired();
        b.Property(u => u.UpdatedAt).IsRequired();
        b.HasIndex(u => u.IsActive);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens");
        b.HasKey(t => t.Id);
        b.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        b.Property(t => t.CreatedByIp).HasMaxLength(64);
        b.Property(t => t.RevokedByIp).HasMaxLength(64);
        b.Property(t => t.ReasonRevoked).HasMaxLength(100);
        b.Property(t => t.ReplacedByTokenHash).HasMaxLength(128);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasIndex(t => t.FamilyId);
        b.HasIndex(t => new { t.UserId, t.RevokedAt });
        b.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CandidateProfileConfiguration : IEntityTypeConfiguration<CandidateProfile>
{
    public void Configure(EntityTypeBuilder<CandidateProfile> b)
    {
        b.ToTable("candidate_profiles");
        b.Property(p => p.Headline).HasMaxLength(200);
        b.Property(p => p.Summary).HasMaxLength(4000);
        b.Property(p => p.Country).HasMaxLength(100);
        b.Property(p => p.City).HasMaxLength(100);
        b.Property(p => p.SalaryCurrency).HasMaxLength(3);
        b.Property(p => p.Phone).HasMaxLength(30);
        b.Property(p => p.GitHubUrl).HasMaxLength(500);
        b.Property(p => p.LinkedInUrl).HasMaxLength(500);
        b.HasIndex(p => p.UserId).IsUnique();
        b.HasIndex(p => new { p.Visibility, p.VerifiedScore });
        b.HasIndex(p => p.ProfessionId);
        b.HasOne(p => p.User).WithOne().HasForeignKey<CandidateProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(p => p.Profession).WithMany().HasForeignKey(p => p.ProfessionId).OnDelete(DeleteBehavior.SetNull);
        b.ToTable(t => t.HasCheckConstraint("ck_candidate_experience_years", "\"ExperienceYears\" >= 0"));
    }
}

internal sealed class CandidateExperienceConfiguration : IEntityTypeConfiguration<CandidateExperience>
{
    public void Configure(EntityTypeBuilder<CandidateExperience> b)
    {
        b.ToTable("candidate_experiences");
        b.Property(e => e.CompanyName).HasMaxLength(200).IsRequired();
        b.Property(e => e.Position).HasMaxLength(200).IsRequired();
        b.Property(e => e.Description).HasMaxLength(4000);
        b.HasIndex(e => e.CandidateProfileId);
        b.HasOne(e => e.CandidateProfile).WithMany(p => p.Experiences).HasForeignKey(e => e.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CandidateEducationConfiguration : IEntityTypeConfiguration<CandidateEducation>
{
    public void Configure(EntityTypeBuilder<CandidateEducation> b)
    {
        b.ToTable("candidate_educations");
        b.Property(e => e.Institution).HasMaxLength(200).IsRequired();
        b.Property(e => e.FieldOfStudy).HasMaxLength(200);
        b.HasIndex(e => e.CandidateProfileId);
        b.HasOne(e => e.CandidateProfile).WithMany(p => p.Educations).HasForeignKey(e => e.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EmployerProfileConfiguration : IEntityTypeConfiguration<EmployerProfile>
{
    public void Configure(EntityTypeBuilder<EmployerProfile> b)
    {
        b.ToTable("employer_profiles");
        b.Property(p => p.PositionTitle).HasMaxLength(150);
        b.Property(p => p.Phone).HasMaxLength(30);
        b.HasIndex(p => p.UserId).IsUnique();
        b.HasOne(p => p.User).WithOne().HasForeignKey<EmployerProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> b)
    {
        b.ToTable("companies");
        b.Property(c => c.Name).HasMaxLength(200).IsRequired();
        b.Property(c => c.Description).HasMaxLength(4000);
        b.Property(c => c.Website).HasMaxLength(500);
        b.Property(c => c.Industry).HasMaxLength(100);
        b.Property(c => c.Location).HasMaxLength(200);
        b.HasIndex(c => c.Name);
        b.HasOne(c => c.CreatedBy).WithMany().HasForeignKey(c => c.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CompanyMemberConfiguration : IEntityTypeConfiguration<CompanyMember>
{
    public void Configure(EntityTypeBuilder<CompanyMember> b)
    {
        b.ToTable("company_members");
        b.HasIndex(m => new { m.CompanyId, m.UserId }).IsUnique();
        b.HasIndex(m => m.UserId);
        b.HasOne(m => m.Company).WithMany(c => c.Members).HasForeignKey(m => m.CompanyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
