using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SkillProof.Domain.Entities;

namespace SkillProof.Infrastructure.Persistence.Configurations;

internal sealed class SkillCategoryConfiguration : IEntityTypeConfiguration<SkillCategory>
{
    public void Configure(EntityTypeBuilder<SkillCategory> b)
    {
        b.ToTable("skill_categories");
        b.Property(c => c.Name).HasMaxLength(100).IsRequired();
        b.Property(c => c.Description).HasMaxLength(1000);
        b.HasIndex(c => c.Name).IsUnique();
    }
}

internal sealed class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> b)
    {
        b.ToTable("skills");
        b.Property(s => s.Name).HasMaxLength(100).IsRequired();
        b.Property(s => s.Description).HasMaxLength(1000);
        b.HasIndex(s => s.Name).IsUnique();
        b.HasIndex(s => s.CategoryId);
        b.HasOne(s => s.Category).WithMany(c => c.Skills).HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProfessionConfiguration : IEntityTypeConfiguration<Profession>
{
    public void Configure(EntityTypeBuilder<Profession> b)
    {
        b.ToTable("professions");
        b.Property(p => p.Name).HasMaxLength(100).IsRequired();
        b.Property(p => p.Description).HasMaxLength(1000);
        b.HasIndex(p => p.Name).IsUnique();
    }
}

internal sealed class ProfessionSkillConfiguration : IEntityTypeConfiguration<ProfessionSkill>
{
    public void Configure(EntityTypeBuilder<ProfessionSkill> b)
    {
        b.ToTable("profession_skills");
        b.HasKey(x => new { x.ProfessionId, x.SkillId });
        b.HasIndex(x => x.SkillId);
        b.HasOne(x => x.Profession).WithMany(p => p.Skills).HasForeignKey(x => x.ProfessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Skill).WithMany().HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CandidateSkillConfiguration : IEntityTypeConfiguration<CandidateSkill>
{
    public void Configure(EntityTypeBuilder<CandidateSkill> b)
    {
        b.ToTable("candidate_skills");
        b.Ignore(s => s.IsVerified);
        b.HasIndex(s => new { s.CandidateProfileId, s.SkillId }).IsUnique();
        b.HasIndex(s => new { s.SkillId, s.VerifiedLevel });
        b.HasOne(s => s.CandidateProfile).WithMany(p => p.Skills).HasForeignKey(s => s.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.Skill).WithMany().HasForeignKey(s => s.SkillId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_candidate_skill_score", "\"VerifiedScore\" IS NULL OR (\"VerifiedScore\" >= 0 AND \"VerifiedScore\" <= 100)"));
    }
}
